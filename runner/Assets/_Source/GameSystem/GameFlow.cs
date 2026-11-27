using System;
using CameraSystem;
using ControlSystem;
using PlayerSystem;
using TrackSystem;
using UISystem;
using UnityEngine;

namespace GameSystem
{
    public enum RunState
    {
        Ready,   // заставка с подсказкой
        Running, // забег
        Crashed, // удар: короткая пауза перед итогом
        Result   // итог и кнопка нового забега
    }

    // Игровой цикл: старт по нажатию, забег, столкновение, итог, новый забег.
    // Каждый кадр передаёт команды игрока бегуну, разгоняет забег, достраивает дорогу и обновляет экран.
    public sealed class GameFlow : MonoBehaviour
    {
        [SerializeField] RunnerSettings settings;
        [SerializeField] RunnerMotor runner;
        [SerializeField] RunnerView runnerView;
        [SerializeField] TrackGenerator track;
        [SerializeField] FollowCamera followCamera;
        [SerializeField] ScreenEffects screenEffects;
        [SerializeField] HudView hud;

        [Tooltip("Пауза между ударом и экраном итога, с")]
        [SerializeField] float resultDelay = 1.1f;

        [Tooltip("0: каждый забег новая дорога. Другое число: всегда одна и та же дорога, удобно для отладки")]
        [SerializeField] int seed;

        readonly IBestScoreStore bestScore = new PlayerPrefsBestScore();
        float stateTime;
        int best;
        bool recordAnnounced;

        public RunState State { get; private set; }
        public RunPace Pace { get; private set; }
        public RunScore Score { get; private set; }
        public RunnerMotor Runner => runner;
        public TrackGenerator Track => track;

        // Источник команд игрока. Тесты подменяют его на свой.
        public IRunnerInput Controls { get; set; } = new KeyboardSwipeInput();

        public event Action<RunState> StateChanged;

        void Awake()
        {
            Pace = new RunPace(settings.speed);
            Score = new RunScore(settings.score);
            runner.Init(settings.lanes, settings.move);
            runner.Crashed += OnCrashed;
            runner.CoinCollected += OnCoinCollected;
            runnerView.Bind(runner);
            followCamera.Bind(runner);
            track.Init(settings.lanes, settings.track, settings.move.jumpHeight, settings.move.jumpDuration);
            hud.StartClicked += StartRun;
            hud.RestartClicked += Restart;

            best = bestScore.Load();
            PrepareRun();
            SetState(RunState.Ready);
            hud.ShowStart(best);
            followCamera.ShowIntro();
        }

        void Update()
        {
            float deltaTime = Time.deltaTime;
            stateTime += deltaTime;
            RunnerCommands commands = Controls.Read();

            switch (State)
            {
                case RunState.Ready:
                    if (commands.Confirm) StartRun();
                    break;
                case RunState.Running:
                    Run(deltaTime, commands);
                    break;
                case RunState.Crashed:
                    if (stateTime >= resultDelay) ShowResult();
                    break;
                case RunState.Result:
                    // Короткая задержка, чтобы нажатие, которым игрок уворачивался в момент удара, не начало забег сразу.
                    if (commands.Confirm && stateTime > 0.35f) Restart();
                    break;
            }
        }

        public void StartRun()
        {
            if (State != RunState.Ready) return;
            SetState(RunState.Running);
            hud.ShowRun();
            followCamera.Chase(1.1f);
        }

        public void Restart()
        {
            if (State != RunState.Result) return;
            PrepareRun();
            SetState(RunState.Running);
            hud.ShowRun();
            followCamera.Chase(0.7f);
        }

        void PrepareRun()
        {
            Pace.Reset();
            Score.Reset();
            recordAnnounced = false;
            runner.ResetRunner();
            runnerView.ResetView();
            track.ResetTrack(seed != 0 ? seed : Environment.TickCount, Pace.Speed);
            followCamera.SetSpeed01(0f);
            if (screenEffects != null) screenEffects.ResetRun();
        }

        void Run(float deltaTime, RunnerCommands commands)
        {
            RunnerBody body = runner.Body;
            for (int i = 0; i < Mathf.Abs(commands.Steer); i++) body.Steer(Math.Sign(commands.Steer));
            if (commands.Jump) body.Jump();
            if (commands.Slide) body.Slide();

            Pace.Tick(deltaTime);
            runner.Step(deltaTime, Pace.Speed);
            Score.SetDistance(runner.Z);
            track.Tick(runner.Z, Pace.Speed, Pace.Difficulty);

            if (State != RunState.Running) return;
            runnerView.SetForwardSpeed(Pace.Speed);
            followCamera.SetSpeed01(Pace.Difficulty);
            if (screenEffects != null) screenEffects.SetSpeed01(Pace.Difficulty);
            hud.UpdateRun(Score.Points, Score.Distance, Score.Coins, Pace.Difficulty, stateTime);

            if (recordAnnounced || best <= 0 || Score.Points <= best) return;
            recordAnnounced = true;
            hud.AnnounceRecord();
        }

        void OnCoinCollected(Coin coin)
        {
            Score.AddCoin();
            hud.PopCoin();
        }

        void OnCrashed(Obstacle obstacle)
        {
            runnerView.SetForwardSpeed(0f);
            followCamera.ShowCrash();
            hud.Crash();
            if (screenEffects != null)
            {
                screenEffects.Hit();
                screenEffects.SetSpeed01(0f);
            }
            SetState(RunState.Crashed);
        }

        void ShowResult()
        {
            bool newBest = Score.Points > best;
            if (newBest)
            {
                best = Score.Points;
                bestScore.Save(best);
            }
            SetState(RunState.Result);
            hud.ShowResult(Score.Points, Score.Distance, Score.Coins, best, newBest);
            if (screenEffects != null) screenEffects.Dim(true);
        }

        void SetState(RunState state)
        {
            State = state;
            stateTime = 0f;
            StateChanged?.Invoke(state);
        }
    }
}
