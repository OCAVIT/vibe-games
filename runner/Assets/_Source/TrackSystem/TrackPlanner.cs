using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrackSystem
{
    public enum ObstacleKind
    {
        Hurdle, // низкий барьер: перепрыгнуть
        Gate,   // перекладина над дорогой: проехать подкатом
        Wall,   // стена во всю высоту: уйти на другую полосу
        Train   // длинный состав: уйти на другую полосу, стоит только на крайних полосах
    }

    // Шаблоны участков дороги. Чередуются, чтобы у забега был ритм: плотные связки и передышки.
    public enum PatternKind
    {
        Scatter,  // одиночный ряд из одного-трёх препятствий
        Slalom,   // змейка: стены во всю ширину, свободная полоса перескакивает с края на край
        Corridor, // коридор между двумя составами, внутри барьеры и перекладины
        Wave,     // барьеры или перекладины во всю ширину, иногда две волны подряд
        Breather  // передышка без препятствий, монеты волной через все полосы или дугами в воздухе
    }

    public readonly struct ObstaclePlacement
    {
        public readonly ObstacleKind Kind;
        public readonly int Lane;
        public readonly float Z;

        public ObstaclePlacement(ObstacleKind kind, int lane, float z)
        {
            Kind = kind;
            Lane = lane;
            Z = z;
        }
    }

    public readonly struct CoinPlacement
    {
        public readonly float X;
        public readonly float Z;
        public readonly float Height;

        public CoinPlacement(float x, float z, float height)
        {
            X = x;
            Z = z;
            Height = height;
        }
    }

    // Правила генерации: какие препятствия встанут дальше и как лягут монеты. Сам ничего не создаёт на сцене.
    // Честность дороги:
    // - в каждом ряду хотя бы одна полоса проходима: пустая, с барьером или с перекладиной;
    // - составы стоят только на крайних полосах, поэтому средняя полоса между рядами всегда свободна
    //   и через неё можно перейти с левой полосы на правую.
    // Монеты складываются в фигуры: плавный переход на безопасную полосу, змейка через слалом, дуга по траектории прыжка,
    // низкая цепочка под перекладиной, волна через все полосы. Фигура, задевающая препятствие, не ставится целиком.
    public sealed class TrackPlanner
    {
        enum Cell { Free, Hurdle, Gate, Wall, Train, Covered }

        struct Footprint
        {
            public int Lane;
            public float Start;
            public float End;
            public ObstacleKind Kind;
        }

        const int MaxRows = 6;
        // Самая длинная цепочка монет в одной фигуре. Змейка через слалом может быть чуть длиннее из-за перехода между полосами.
        const int MaxChain = 7;
        const float ShapeGap = 3f;
        const float CoinRadius = 0.35f;
        const float ObstacleHalfWidth = 1.15f;
        const float LowCoinHeight = 0.45f;

        readonly LaneLayout lanes;
        readonly TrackSettings track;
        readonly Func<ObstacleKind, float> lengthOf;
        readonly float jumpHeight;
        readonly float jumpDuration;
        readonly Cell[] cells;
        readonly Cell[] request;
        readonly float[] trainEnds;
        readonly Cell[][] rowCells = new Cell[MaxRows][];
        readonly float[] rowZ = new float[MaxRows];
        readonly List<int> candidates = new List<int>();
        readonly List<Footprint> footprints = new List<Footprint>();
        readonly List<CoinPlacement> shape = new List<CoinPlacement>();
        System.Random random = new System.Random(1);
        List<ObstaclePlacement> obstacles;
        List<CoinPlacement> coins;
        int rowCount;
        float speed;
        float difficulty;
        float coinCursor;
        int coinLane;

        public TrackPlanner(LaneLayout lanes, TrackSettings track, Func<ObstacleKind, float> lengthOf, float jumpHeight, float jumpDuration)
        {
            this.lanes = lanes;
            this.track = track;
            this.lengthOf = lengthOf;
            this.jumpHeight = jumpHeight;
            this.jumpDuration = jumpDuration;
            cells = new Cell[lanes.count];
            request = new Cell[lanes.count];
            trainEnds = new float[lanes.count];
            for (int i = 0; i < MaxRows; i++) rowCells[i] = new Cell[lanes.count];
            Reset(1);
        }

        // Где начнётся следующий шаблон.
        public float NextZ { get; private set; }
        public PatternKind LastPattern { get; private set; }

        public void Reset(int seed)
        {
            random = new System.Random(seed);
            for (int lane = 0; lane < trainEnds.Length; lane++) trainEnds[lane] = float.NegativeInfinity;
            footprints.Clear();
            NextZ = track.safeStart;
            coinCursor = 4f;
            coinLane = lanes.Middle;
            LastPattern = PatternKind.Breather;
        }

        // Расстояние между шаблонами: время на реакцию сокращается с ростом сложности, а метры растут вместе со скоростью.
        public float Gap(float currentSpeed, float currentDifficulty)
        {
            float time = Mathf.Lerp(track.startGapTime, track.minGapTime, Mathf.Clamp01(currentDifficulty));
            return Mathf.Max(track.minGap, currentSpeed * time);
        }

        // Планирует следующий шаблон с NextZ: препятствия и монеты добавляются в списки, NextZ сдвигается дальше.
        public void PlanNext(float currentSpeed, float currentDifficulty, List<ObstaclePlacement> obstacleOutput, List<CoinPlacement> coinOutput)
        {
            obstacles = obstacleOutput;
            coins = coinOutput;
            speed = Mathf.Max(1f, currentSpeed);
            difficulty = Mathf.Clamp01(currentDifficulty);
            rowCount = 0;

            PatternKind pattern = PickPattern();
            float end = pattern switch
            {
                PatternKind.Slalom => Slalom(NextZ),
                PatternKind.Corridor => Corridor(NextZ),
                PatternKind.Wave => Wave(NextZ),
                PatternKind.Breather => Breather(NextZ),
                _ => Scatter(NextZ)
            };

            LastPattern = pattern;
            float breath = pattern == PatternKind.Scatter || pattern == PatternKind.Breather ? 1f : 1.3f;
            NextZ = end + Gap(speed, difficulty) * breath;
            footprints.RemoveAll(footprint => footprint.End < end - 80f);
        }

        PatternKind PickPattern()
        {
            if (lanes.count < 3) return PatternKind.Scatter;

            float scatter = Mathf.Lerp(3.2f, 1.4f, difficulty);
            float wave = difficulty >= 0.08f ? 0.75f : 0f;
            float slalom = difficulty >= 0.15f ? Mathf.Lerp(0.7f, 1.3f, difficulty) : 0f;
            float corridor = difficulty >= 0.3f && SidesFree(NextZ) ? Mathf.Lerp(0.6f, 1.1f, difficulty) : 0f;
            bool afterIntense = LastPattern == PatternKind.Slalom || LastPattern == PatternKind.Corridor || LastPattern == PatternKind.Wave;
            float breather = LastPattern == PatternKind.Breather ? 0f : afterIntense ? 0.9f : 0.2f;

            // Один и тот же особый шаблон дважды подряд не идёт.
            if (LastPattern == PatternKind.Wave) wave = 0f;
            if (LastPattern == PatternKind.Slalom) slalom = 0f;
            if (LastPattern == PatternKind.Corridor) corridor = 0f;

            double roll = random.NextDouble() * (scatter + wave + slalom + corridor + breather);
            if ((roll -= scatter) < 0) return PatternKind.Scatter;
            if ((roll -= wave) < 0) return PatternKind.Wave;
            if ((roll -= slalom) < 0) return PatternKind.Slalom;
            if ((roll -= corridor) < 0) return PatternKind.Corridor;
            return PatternKind.Breather;
        }

        // ---------- Шаблоны ----------

        float Scatter(float z)
        {
            candidates.Clear();
            for (int lane = 0; lane < lanes.count; lane++)
            {
                if (trainEnds[lane] <= z) candidates.Add(lane);
            }
            int count = Mathf.Min(ObstacleCount(), candidates.Count);
            for (int i = 0; i < count; i++)
            {
                int pick = random.Next(candidates.Count);
                request[candidates[pick]] = PickKind(candidates[pick]);
                candidates.RemoveAt(pick);
            }
            Row(z);

            // Монеты не у каждого ряда, и только одна короткая фигура: дуга, низкая цепочка или подводка к проходимой полосе.
            int coinRowLane = PassableLane(0, coinLane);
            if (random.NextDouble() < track.coinChance)
            {
                bool free = rowCells[0][coinRowLane] == Cell.Free;
                if (free && random.NextDouble() < 0.6) LeadIn(RowShapeStart(0, coinRowLane), coinRowLane);
                else ThroughRow(0, coinRowLane);
            }
            coinCursor = Mathf.Max(coinCursor, z + 3f);
            return z;
        }

        float Slalom(float z)
        {
            int rows = difficulty > 0.6f ? 4 : 3;
            float spacing = Mathf.Max(track.minGap * 0.9f, speed * Mathf.Lerp(1f, 0.72f, difficulty));
            int open = OpenLane(z, random.Next(2) == 0 ? 0 : lanes.count - 1);
            var openLanes = new int[rows];
            for (int i = 0; i < rows; i++)
            {
                float rowAt = z + i * spacing;
                open = OpenLane(rowAt, i == 0 ? open : NextOpenLane(open));
                openLanes[i] = open;
                for (int lane = 0; lane < lanes.count; lane++)
                {
                    if (lane == open) continue;
                    bool mixed = difficulty > 0.55f && random.NextDouble() < 0.25;
                    request[lane] = mixed ? (random.NextDouble() < 0.5 ? Cell.Hurdle : Cell.Gate) : Cell.Wall;
                }
                Row(rowAt);
            }

            // Короткая змейка из монет на одном переходе: через проём в стенах и плавно к проёму следующего ряда.
            if (random.NextDouble() < track.coinChance + 0.2)
            {
                int segment = random.Next(rows - 1);
                float x = lanes.X(openLanes[segment]);
                shape.Clear();
                float last = AddLine(x, rowZ[segment] - 1.6f, rowZ[segment] + 1.6f, track.coinHeight);
                AddSwitch(x, lanes.X(openLanes[segment + 1]), Mathf.Max(last + track.coinSpacing, rowZ[segment] + 3.2f),
                    Mathf.Min(rowZ[segment + 1] - 2.6f, last + track.coinSpacing * MaxChain));
                if (CommitShape()) coinLane = openLanes[segment + 1];
            }
            coinCursor = Mathf.Max(coinCursor, rowZ[rows - 1] + 3f);
            return rowZ[rows - 1];
        }

        float Corridor(float z)
        {
            int middle = lanes.Middle;
            request[0] = Cell.Train;
            request[lanes.count - 1] = Cell.Train;
            Row(z);

            float trainEnd = z + lengthOf(ObstacleKind.Train);
            float first = z + Mathf.Max(5f, speed * 0.3f);
            float step = Mathf.Max(10f, speed * 0.6f);
            int inner = difficulty > 0.55f ? 2 : 1;
            for (int i = 0; i < inner; i++)
            {
                float innerZ = first + i * step;
                if (innerZ > trainEnd - 4f) break;
                request[middle] = random.NextDouble() < 0.5 ? Cell.Hurdle : Cell.Gate;
                Row(innerZ);
            }

            // В коридоре монеты только у препятствий: дуга над барьером, низкая цепочка под перекладиной.
            if (random.NextDouble() < track.coinChance + 0.1)
            {
                for (int i = 1; i < rowCount; i++) ThroughRow(i, middle);
            }
            coinLane = middle;
            coinCursor = Mathf.Max(coinCursor, trainEnd);
            return Mathf.Max(rowZ[rowCount - 1], z + lengthOf(ObstacleKind.Train) * 0.5f);
        }

        float Wave(float z)
        {
            Cell first = random.NextDouble() < 0.55 ? Cell.Hurdle : Cell.Gate;
            for (int lane = 0; lane < lanes.count; lane++) request[lane] = first;
            Row(z);

            float end = z;
            if (difficulty > 0.4f && random.NextDouble() < 0.5)
            {
                end = z + Mathf.Max(11f, speed * 0.65f);
                Cell second = first == Cell.Hurdle ? Cell.Gate : Cell.Hurdle;
                for (int lane = 0; lane < lanes.count; lane++) request[lane] = second;
                Row(end);
            }

            if (random.NextDouble() < track.coinChance)
            {
                int coinRowLane = PassableLane(0, random.Next(lanes.count));
                ThroughRow(random.Next(rowCount), coinRowLane);
            }
            coinCursor = Mathf.Max(coinCursor, end + 3f);
            return end;
        }

        // Передышка без препятствий. Иногда здесь одна фигура: изгиб через все полосы или дуга в воздухе, за которой нужно прыгнуть.
        float Breather(float z)
        {
            float length = Mathf.Max(24f, speed * 1.7f);
            float start = Mathf.Max(coinCursor, z - 6f) + track.coinSpacing;
            float end = z + length;

            if (random.NextDouble() < track.coinChance + 0.1)
            {
                shape.Clear();
                if (random.NextDouble() < 0.5)
                {
                    AddSine(start, Mathf.Min(end, start + track.coinSpacing * (MaxChain + 3)));
                }
                else
                {
                    int lane = random.Next(lanes.count);
                    AddAirArc(lanes.X(lane), start + ArcHalfLength() + 2f);
                    coinLane = lane;
                }
                CommitShape();
            }
            coinCursor = Mathf.Max(coinCursor, end);
            return z + length * 0.6f;
        }

        // ---------- Ряды ----------

        // Ставит ряд на z из request: полосы под составом пропускаются, хотя бы одна полоса остаётся проходимой.
        void Row(float z)
        {
            for (int lane = 0; lane < cells.Length; lane++)
            {
                Cell wanted = request[lane];
                if (wanted == Cell.Train && lane == lanes.Middle) wanted = Cell.Wall;
                cells[lane] = trainEnds[lane] > z ? Cell.Covered : wanted;
                request[lane] = Cell.Free;
            }
            EnsurePassable();

            for (int lane = 0; lane < cells.Length; lane++)
            {
                if (!TryKind(cells[lane], out ObstacleKind kind)) continue;
                obstacles.Add(new ObstaclePlacement(kind, lane, z));
                float end = z + lengthOf(kind);
                footprints.Add(new Footprint { Lane = lane, Start = z, End = end, Kind = kind });
                if (kind == ObstacleKind.Train) trainEnds[lane] = end;
            }

            if (rowCount >= MaxRows) return;
            Array.Copy(cells, rowCells[rowCount], cells.Length);
            rowZ[rowCount] = z;
            rowCount++;
        }

        // Если закрыты все полосы, одна стена или состав становится барьером или перекладиной.
        // Средняя полоса никогда не занята составом, поэтому заменить всегда есть что.
        void EnsurePassable()
        {
            candidates.Clear();
            for (int lane = 0; lane < cells.Length; lane++)
            {
                if (IsPassable(cells[lane])) return;
                if (cells[lane] == Cell.Wall || cells[lane] == Cell.Train) candidates.Add(lane);
            }
            int pick = candidates[random.Next(candidates.Count)];
            cells[pick] = random.NextDouble() < 0.5 ? Cell.Hurdle : Cell.Gate;
        }

        // В начале по одному препятствию в ряд, потом всё чаще по два, ближе к максимуму бывают и три.
        int ObstacleCount()
        {
            double roll = random.NextDouble();
            if (difficulty < 0.12f) return 1;
            if (difficulty < 0.45f) return roll < 0.25 + difficulty ? 2 : 1;
            return roll < 0.15 + difficulty * 0.35 ? 3 : 2;
        }

        Cell PickKind(int lane)
        {
            const float Wall = 1f;
            const float Hurdle = 1f;
            float gate = Mathf.Lerp(0.45f, 1f, difficulty);
            float train = lane != lanes.Middle && difficulty >= 0.15f ? Mathf.Lerp(0.35f, 0.9f, difficulty) : 0f;

            double roll = random.NextDouble() * (Wall + Hurdle + gate + train);
            if ((roll -= Wall) < 0) return Cell.Wall;
            if ((roll -= Hurdle) < 0) return Cell.Hurdle;
            if ((roll -= gate) < 0) return Cell.Gate;
            return Cell.Train;
        }

        bool SidesFree(float z) => trainEnds[0] <= z && trainEnds[lanes.count - 1] <= z;

        // Полоса, не занятая составом на z: нужная, если свободна, иначе ближайшая к ней.
        int OpenLane(float z, int wanted)
        {
            int best = lanes.Middle;
            int bestDistance = int.MaxValue;
            for (int lane = 0; lane < lanes.count; lane++)
            {
                if (trainEnds[lane] > z) continue;
                int distance = Mathf.Abs(lane - wanted);
                if (distance >= bestDistance) continue;
                best = lane;
                bestDistance = distance;
            }
            return best;
        }

        // Следующая свободная полоса змейки: с края чаще на противоположный край, из середины на любой край.
        int NextOpenLane(int open)
        {
            int last = lanes.count - 1;
            if (open == 0 || open == last) return random.NextDouble() < 0.75 ? last - open : lanes.Middle;
            return random.Next(2) == 0 ? 0 : last;
        }

        // Проходимая полоса ряда: нужная, если проходима, иначе ближайшая к ней.
        int PassableLane(int row, int wanted)
        {
            Cell[] row0 = rowCells[row];
            int best = lanes.Middle;
            int bestDistance = int.MaxValue;
            for (int lane = 0; lane < lanes.count; lane++)
            {
                if (!IsPassable(row0[lane])) continue;
                int distance = Mathf.Abs(lane - wanted);
                if (distance >= bestDistance) continue;
                best = lane;
                bestDistance = distance;
            }
            return best;
        }

        // ---------- Монеты ----------

        // Подводка к ряду: цепочка от места, где кончились прошлые монеты, к проходимой полосе ряда.
        // Если полоса другая, цепочка плавно перетекает на неё и подсказывает, куда уходить.
        // Цепочка короткая, от 4 до MaxChain монет, и заканчивается за шаг до shapeStart.
        void LeadIn(float shapeStart, int targetLane)
        {
            float end = shapeStart - track.coinSpacing;
            int count = 4 + random.Next(MaxChain - 3);
            float start = Mathf.Max(coinCursor, end - track.coinSpacing * (count - 1));
            float target = lanes.X(targetLane);
            int from = coinLane;
            coinLane = targetLane;
            if (end - start < track.coinSpacing * 2.5f) return;

            shape.Clear();
            if (from != targetLane) AddSwitch(lanes.X(from), target, start, end);
            else AddLine(target, start, end, track.coinHeight);
            if (CommitShape()) return;

            shape.Clear();
            AddLine(target, Mathf.Max(start, end - track.coinSpacing * 3f), end, track.coinHeight);
            CommitShape();
        }

        // Монеты на самом ряду: дуга над барьером, низкая цепочка под перекладиной, короткая цепочка через пустую полосу.
        void ThroughRow(int row, int lane)
        {
            float z = rowZ[row];
            float x = lanes.X(lane);
            shape.Clear();
            switch (rowCells[row][lane])
            {
                case Cell.Hurdle:
                    AddArc(x, z + lengthOf(ObstacleKind.Hurdle) * 0.5f);
                    break;
                case Cell.Gate:
                    AddLine(x, z - 1.4f, z + 1.8f, LowCoinHeight);
                    break;
                case Cell.Free:
                    AddLine(x, z - 2.4f, z + 2.4f, track.coinHeight);
                    break;
                default:
                    return;
            }
            if (CommitShape()) coinLane = lane;
            coinCursor = Mathf.Max(coinCursor, z + 3f);
        }

        // Откуда начинаются монеты ряда на этой полосе: у дуги раньше, у низкой цепочки и пустой полосы ближе к ряду.
        float RowShapeStart(int row, int lane)
        {
            float z = rowZ[row];
            return rowCells[row][lane] switch
            {
                Cell.Hurdle => z + lengthOf(ObstacleKind.Hurdle) * 0.5f - ArcHalfLength(),
                Cell.Gate => z - 1.4f,
                _ => z - 2.4f
            };
        }

        float ArcHalfLength() => speed * jumpDuration * 0.5f * 0.85f;

        // Дуга по траектории прыжка: если прыгнуть вовремя, монеты собираются сами. 5 или 7 монет, на большой скорости реже.
        void AddArc(float x, float centerZ)
        {
            float half = ArcHalfLength();
            int count = Mathf.Clamp(Mathf.RoundToInt(half * 2f / 2f), 5, MaxChain) | 1;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1) * 2f - 1f;
                shape.Add(new CoinPlacement(x, centerZ + u * half, track.coinHeight + jumpHeight * 0.85f * (1f - u * u)));
            }
        }

        // Монеты в воздухе на пустой дороге: висят на высоте обычной монеты плюс высота прыжка.
        // Стоя до них не дотянуться, в прыжке они собираются почти на всём его протяжении.
        void AddAirArc(float x, float centerZ)
        {
            float half = speed * jumpDuration * 0.5f * 0.7f;
            float top = track.coinHeight + jumpHeight;
            const int Count = 5;
            for (int i = 0; i < Count; i++)
            {
                float u = i / (float)(Count - 1) * 2f - 1f;
                shape.Add(new CoinPlacement(x, centerZ + u * half, top - jumpHeight * 0.1f * u * u));
            }
        }

        // Возвращает Z последней монеты, чтобы следующая часть фигуры продолжила шаг без наложения.
        float AddLine(float x, float start, float end, float height)
        {
            float last = start - track.coinSpacing;
            for (float z = start; z <= end + 0.01f; z += track.coinSpacing)
            {
                shape.Add(new CoinPlacement(x, z, height));
                last = z;
            }
            return last;
        }

        // Плавный переход между полосами по S-кривой.
        float AddSwitch(float fromX, float toX, float start, float end)
        {
            float last = start - track.coinSpacing;
            if (end <= start) return last;
            for (float z = start; z <= end + 0.01f; z += track.coinSpacing)
            {
                float t = Mathf.InverseLerp(start, end, z);
                shape.Add(new CoinPlacement(Mathf.Lerp(fromX, toX, t * t * (3f - 2f * t)), z, track.coinHeight));
                last = z;
            }
            return last;
        }

        // Волна через все полосы.
        void AddSine(float start, float end)
        {
            float amplitude = (lanes.count - 1) * 0.5f * lanes.width;
            float period = Mathf.Max(18f, speed * 1.3f);
            float phase = random.NextDouble() < 0.5 ? 0f : Mathf.PI;
            float center = lanes.X(lanes.Middle);
            for (float z = start; z <= end + 0.01f; z += track.coinSpacing)
            {
                float x = center + amplitude * Mathf.Sin(phase + (z - start) / period * Mathf.PI * 2f);
                shape.Add(new CoinPlacement(x, z, track.coinHeight));
            }
        }

        // Фигура ставится целиком, только если ни одна монета не задевает препятствие
        // и она не прилипает к предыдущей фигуре: между ними остаётся разрыв не меньше ShapeGap шагов.
        bool CommitShape()
        {
            if (shape.Count == 0) return false;
            if (shape[0].Z < coinCursor - 0.01f) return false;
            foreach (CoinPlacement coin in shape)
            {
                if (!IsClear(coin)) return false;
            }
            float last = coinCursor;
            foreach (CoinPlacement coin in shape)
            {
                coins.Add(coin);
                last = Mathf.Max(last, coin.Z);
            }
            coinCursor = last + track.coinSpacing * ShapeGap;
            return true;
        }

        bool IsClear(CoinPlacement coin)
        {
            foreach (Footprint footprint in footprints)
            {
                if (Mathf.Abs(coin.X - lanes.X(footprint.Lane)) > ObstacleHalfWidth + CoinRadius) continue;
                if (coin.Z < footprint.Start - 0.7f || coin.Z > footprint.End + 0.7f) continue;
                if (footprint.Kind == ObstacleKind.Hurdle && coin.Height > 1.35f) continue;
                if (footprint.Kind == ObstacleKind.Gate && coin.Height < 0.7f) continue;
                return false;
            }
            return true;
        }

        static bool IsPassable(Cell cell) => cell == Cell.Free || cell == Cell.Hurdle || cell == Cell.Gate;

        static bool TryKind(Cell cell, out ObstacleKind kind)
        {
            switch (cell)
            {
                case Cell.Hurdle:
                    kind = ObstacleKind.Hurdle;
                    return true;
                case Cell.Gate:
                    kind = ObstacleKind.Gate;
                    return true;
                case Cell.Wall:
                    kind = ObstacleKind.Wall;
                    return true;
                case Cell.Train:
                    kind = ObstacleKind.Train;
                    return true;
                default:
                    kind = ObstacleKind.Hurdle;
                    return false;
            }
        }
    }
}
