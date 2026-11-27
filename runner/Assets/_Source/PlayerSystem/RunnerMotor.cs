using System;
using TrackSystem;
using UnityEngine;

namespace PlayerSystem
{
    // Бегун на сцене: двигает объект по данным RunnerBody и проверяет хитбоксом столкновения с препятствиями и монетами.
    // Путь за кадр делится на шаги не длиннее MaxStep, поэтому на большой скорости и низком FPS бегун не проскакивает тонкие барьеры.
    public sealed class RunnerMotor : MonoBehaviour
    {
        const float MaxStep = 0.25f;

        enum Contact { None, Side, Crash }

        readonly Collider[] hits = new Collider[16];
        LaneLayout lanes;
        MoveSettings move;

        public RunnerBody Body { get; private set; }
        public bool Alive { get; private set; }
        public float Z => transform.position.z;
        public float LaneSpeed => lanes.width / move.laneChangeTime;
        public float LaneWidth => lanes.width;

        public event Action<Obstacle> Crashed;
        public event Action<Coin> CoinCollected;

        public void Init(LaneLayout laneLayout, MoveSettings moveSettings)
        {
            lanes = laneLayout;
            move = moveSettings;
            Body = new RunnerBody(lanes, move);
            ResetRunner();
        }

        public void ResetRunner()
        {
            Body.Reset();
            Alive = true;
            transform.position = new Vector3(Body.X, 0f, 0f);
        }

        public void Step(float deltaTime, float forwardSpeed)
        {
            if (!Alive) return;
            Vector3 from = transform.position;
            Body.Tick(deltaTime);
            var to = new Vector3(Body.X, Body.Y, from.z + forwardSpeed * deltaTime);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / MaxStep));

            Vector3 previous = from;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 point = Vector3.Lerp(from, to, (float)i / steps);
                Contact contact = Probe(previous, point);
                if (contact == Contact.Side)
                {
                    // Сбоку дальше не пройти: бегун остаётся на прежнем X, а RunnerBody уже ведёт его обратно на свою полосу.
                    from.x = to.x = point.x = previous.x;
                    Body.HoldX(previous.x);
                    contact = Probe(previous, point);
                }
                transform.position = point;
                if (contact == Contact.Crash) return;
                previous = point;
            }
        }

        // Хитбокс по ногам бегуна: в подкате он ниже.
        public Bounds HitBox(Vector3 feet)
        {
            float height = Body.Height;
            return new Bounds(feet + Vector3.up * (height * 0.5f), new Vector3(move.width, height, move.depth));
        }

        Contact Probe(Vector3 previous, Vector3 point)
        {
            Contact result = Contact.None;
            Bounds box = HitBox(point);
            int count = Physics.OverlapBoxNonAlloc(box.center, box.extents, hits, Quaternion.identity,
                Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i];
                if (hit.TryGetComponent(out Coin coin))
                {
                    if (coin.Collected) continue;
                    coin.Collect();
                    CoinCollected?.Invoke(coin);
                    continue;
                }

                if (!hit.TryGetComponent(out Obstacle obstacle)) continue;
                if (IsSideHit(HitBox(previous), hit.bounds))
                {
                    Body.BounceBack();
                    result = Contact.Side;
                    continue;
                }

                Alive = false;
                Crashed?.Invoke(obstacle);
                return Contact.Crash;
            }
            return result;
        }

        // Удар сбоку: на прошлом шаге бегун уже шёл вровень с препятствием, но ещё не заходил на него по X.
        // Тогда он отскакивает на свою полосу. Удар спереди, сверху или снизу заканчивает забег.
        static bool IsSideHit(Bounds before, Bounds obstacle)
        {
            const float Tolerance = 0.05f;
            bool alongside = before.max.z > obstacle.min.z + Tolerance && before.min.z < obstacle.max.z - Tolerance;
            bool overlappedX = before.max.x > obstacle.min.x && before.min.x < obstacle.max.x;
            return alongside && !overlappedX;
        }
    }
}
