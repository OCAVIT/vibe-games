using UnityEngine;

namespace ControlSystem
{
    // Команды игрока за один кадр.
    public struct RunnerCommands
    {
        public int Steer;     // -1 влево, +1 вправо
        public bool Jump;
        public bool Slide;
        public bool Confirm;  // старт и новый забег
    }

    public interface IRunnerInput
    {
        RunnerCommands Read();
    }

    // Клавиатура и свайпы.
    // Свайп срабатывает, как только палец или мышь прошли порог, не дожидаясь отпускания: так управление отзывчивее.
    // На телефоне Unity отдаёт первое касание как левую кнопку мыши, поэтому один код работает и для мыши, и для пальца.
    public sealed class KeyboardSwipeInput : IRunnerInput
    {
        const float SwipeInches = 0.2f;
        const float FallbackSwipePixels = 45f;

        Vector2 pressPosition;
        bool pressed;
        bool swiped;

        static float SwipeThreshold => Screen.dpi > 0f
            ? Mathf.Clamp(Screen.dpi * SwipeInches, 25f, 120f)
            : FallbackSwipePixels;

        public RunnerCommands Read()
        {
            var commands = new RunnerCommands();
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) commands.Steer -= 1;
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) commands.Steer += 1;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.Space)) commands.Jump = true;
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) commands.Slide = true;
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.R)) commands.Confirm = true;
            ReadSwipe(ref commands);
            return commands;
        }

        void ReadSwipe(ref RunnerCommands commands)
        {
            if (Input.GetMouseButtonDown(0))
            {
                pressPosition = Input.mousePosition;
                pressed = true;
                swiped = false;
            }

            if (pressed && !swiped && Input.GetMouseButton(0))
            {
                Vector2 delta = (Vector2)Input.mousePosition - pressPosition;
                if (delta.magnitude >= SwipeThreshold)
                {
                    swiped = true;
                    if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y)) commands.Steer += delta.x > 0f ? 1 : -1;
                    else if (delta.y > 0f) commands.Jump = true;
                    else commands.Slide = true;
                }
            }

            if (Input.GetMouseButtonUp(0))
            {
                if (pressed && !swiped) commands.Confirm = true;
                pressed = false;
            }
        }
    }
}
