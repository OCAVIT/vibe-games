using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BuildSystem
{
    // Контроллер анимаций бегуна из клипов Runner.fbx: Idle, Run, Jump, Slide, DodgeLeft, DodgeRight, Stumble, Death.
    // Параметры совпадают с теми, что передаёт RunnerView. Темп бега RunRate растёт вместе со скоростью забега.
    static class RunnerAnimator
    {
        const string ControllerPath = Parts.Root + "/Animations/Runner.controller";

        public static AnimatorController Build(string modelPath)
        {
            Dictionary<string, AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(modelPath)
                .OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview__"))
                .ToDictionary(clip => clip.name);
            if (!clips.ContainsKey("Run")) return null;

            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
                ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            Clear(controller);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("RunRate", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Sliding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            foreach (string trigger in new[] { "Jump", "DodgeLeft", "DodgeRight", "Stumble" })
            {
                controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
            }
            AnimatorControllerParameter[] parameters = controller.parameters;
            foreach (AnimatorControllerParameter parameter in parameters)
            {
                if (parameter.name == "Grounded") parameter.defaultBool = true;
                if (parameter.name == "RunRate") parameter.defaultFloat = 1f;
            }
            controller.parameters = parameters;

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idle = State(machine, "Idle", clips, new Vector3(300f, 0f));
            AnimatorState run = State(machine, "Run", clips, new Vector3(300f, 120f));
            run.speedParameterActive = true;
            run.speedParameter = "RunRate";
            AnimatorState jump = State(machine, "Jump", clips, new Vector3(560f, 60f));
            AnimatorState slide = State(machine, "Slide", clips, new Vector3(560f, 160f));
            AnimatorState dodgeLeft = State(machine, "DodgeLeft", clips, new Vector3(560f, 260f));
            AnimatorState dodgeRight = State(machine, "DodgeRight", clips, new Vector3(560f, 340f));
            AnimatorState stumble = State(machine, "Stumble", clips, new Vector3(300f, 300f));
            AnimatorState death = State(machine, "Death", clips, new Vector3(40f, 200f));
            machine.defaultState = idle;

            Link(idle, run, 0.15f).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            Link(run, idle, 0.2f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            // Переходы из любого состояния, по важности: падение, подкат, прыжок, спотыкание, уклоны.
            Any(machine, death, 0.06f).AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            AnimatorStateTransition toSlide = Any(machine, slide, 0.06f);
            toSlide.AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
            toSlide.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            AnimatorStateTransition toJump = Any(machine, jump, 0.05f);
            toJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");
            toJump.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            AnimatorStateTransition toStumble = Any(machine, stumble, 0.05f);
            toStumble.AddCondition(AnimatorConditionMode.If, 0f, "Stumble");
            toStumble.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            foreach ((AnimatorState state, string trigger) in new[] { (dodgeLeft, "DodgeLeft"), (dodgeRight, "DodgeRight") })
            {
                AnimatorStateTransition toDodge = Any(machine, state, 0.04f);
                toDodge.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                toDodge.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
                toDodge.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
                toDodge.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
                Back(state, run, 0.08f);
            }

            Back(jump, run, 0.1f);
            Back(stumble, run, 0.1f);
            Link(slide, run, 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        static void Clear(AnimatorController controller)
        {
            foreach (AnimatorControllerParameter parameter in controller.parameters) controller.RemoveParameter(parameter);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
            foreach (ChildAnimatorState child in machine.states) machine.RemoveState(child.state);
        }

        static AnimatorState State(AnimatorStateMachine machine, string name, Dictionary<string, AnimationClip> clips, Vector3 position)
        {
            AnimatorState state = machine.AddState(name, position);
            if (clips.TryGetValue(name, out AnimationClip clip)) state.motion = clip;
            state.writeDefaultValues = true;
            return state;
        }

        static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = duration;
            return transition;
        }

        // Возврат после короткого клипа: когда он почти доигран.
        static void Back(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = 0.9f;
            transition.duration = duration;
        }

        static AnimatorStateTransition Any(AnimatorStateMachine machine, AnimatorState to, float duration)
        {
            AnimatorStateTransition transition = machine.AddAnyStateTransition(to);
            transition.hasExitTime = false;
            transition.duration = duration;
            transition.canTransitionToSelf = false;
            return transition;
        }
    }
}
