using System.Collections;
using System.Collections.Generic;
using AudioSystem;
using CameraSystem;
using LocationSystem;
using SpellSystem;
using StorySystem;
using UISystem;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameSystem
{
    // Главный сценарий квеста:
    // - заставка, потом сюжет по узлам;
    // - смена локации под затемнением, ракурсы камеры, реплики и выборы;
    // - задачи с заклинаниями и кликами;
    // - музыка и фон глав, звуки событий и интерфейса;
    // - концовки и перезапуск.
    public sealed class QuestFlow : MonoBehaviour, IQuestContext
    {
        [SerializeField] TextAsset story;
        [SerializeField] Location[] locations = new Location[0];
        [SerializeField] Character[] companions = new Character[0];
        [SerializeField] ShotCamera shotCamera;
        [SerializeField] SpellCaster caster;
        [SerializeField] QuestHud hud;
        [SerializeField] VoicePlayer voice;
        [SerializeField] SoundBoard sounds;
        [SerializeField] MusicPlayer music;
        [SerializeField] ParticleSystem burst;
        [SerializeField] string titleLocation = "hall";
        [SerializeField] string titleShot = "title";
        [SerializeField] string titleMusic = "music_title";
        [SerializeField] string titleAmbience = "amb_hall";

        enum Phase
        {
            Title,
            Story,
            Transition,
            Ending
        }

        readonly List<StoryChoice> choiceList = new List<StoryChoice>();
        readonly List<string> choiceTexts = new List<string>();
        StoryGraph graph;
        StoryRunner runner;
        Location location;
        string chapter;
        StoryTask task;
        Hotspot hovered;
        Phase phase;
        bool choicesPending;

        public StoryState State => runner.State;
        public Camera View => shotCamera.View;

        void Awake()
        {
            graph = StoryGraph.Parse(story.text);
            runner = new StoryRunner(graph);
            runner.NodeEntered += OnNode;
            runner.Ended += OnEnded;
            caster.Cast += OnCast;
            caster.Clicked += OnClicked;
            hud.StartClicked += BeginStory;
            hud.RestartClicked += Restart;
            hud.MenuToggled += ToggleMenu;
            foreach (Location place in locations)
            {
                foreach (StoryTask placeTask in place.Tasks) placeTask.Completed += OnTaskCompleted;
            }
        }

        void Start()
        {
            phase = Phase.Title;
            ResetWorld();
            // На заставке Фитиля нет: он появляется вместе с историей.
            foreach (Character companion in companions) companion.gameObject.SetActive(false);
            Enter(titleLocation, titleShot, true);
            int found = 0;
            foreach (StoryEnding ending in graph.Endings) if (Progress.Has(ending.id)) found++;
            hud.ShowTitle(found, graph.Endings.Count);
            hud.SetFade(1f);
            StartCoroutine(hud.FadeTo(0f, 1.4f));
            if (music != null)
            {
                music.PlayMusic(titleMusic, 1.5f);
                music.PlayAmbience(titleAmbience, 2f);
            }
        }

        void Update()
        {
            // Пока игрок рисует знак, слышно мерцание.
            if (sounds != null) sounds.SetLoop("draw", phase == Phase.Story && task != null && caster.Drawing, 0.55f);
            if (phase != Phase.Story || hud.MenuOpen) return;
            if (task != null)
            {
                UpdateHover();
                return;
            }
            if (choicesPending)
            {
                if (!hud.LineFinished)
                {
                    if (AdvancePressed()) hud.RevealLine();
                }
                else if (!hud.ChoicesShown)
                {
                    ShowChoices();
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                    {
                        if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) hud.PickChoice(i);
                    }
                }
                return;
            }
            if (!AdvancePressed()) return;
            if (!hud.LineFinished)
            {
                hud.RevealLine();
                return;
            }
            if (voice != null) voice.Stop();
            if (sounds != null) sounds.PlayUi("ui_advance", 0.7f);
            runner.Continue();
        }

        // ---------- Сюжет ----------

        void BeginStory()
        {
            if (phase != Phase.Title) return;
            if (sounds != null) sounds.PlayUi("start");
            hud.HideTitle();
            foreach (Character companion in companions) companion.Show();
            runner.Begin();
        }

        void Restart()
        {
            StopAllCoroutines();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (sounds != null) sounds.PlayUi("ui_click");
            StartCoroutine(RestartRoutine());
        }

        IEnumerator RestartRoutine()
        {
            phase = Phase.Transition;
            yield return hud.FadeTo(1f, 0.5f);
            hud.HideAll();
            hud.SetFade(1f);
            ResetWorld();
            // Без текущей локации первая глава всегда входит через затемнение и снимает его,
            // даже если перезапуск нажат в том же зале, где история начинается.
            location = null;
            runner.Begin();
        }

        void OnNode(StoryNode node)
        {
            if (node.chapter != chapter)
            {
                StartCoroutine(ChangeChapter(node));
                return;
            }
            Present(node);
        }

        IEnumerator ChangeChapter(StoryNode node)
        {
            StoryChapter next = graph.Chapter(node.chapter);
            bool move = location == null || location.Id != next.id;
            phase = Phase.Transition;
            if (music != null)
            {
                music.PlayMusic(next.music, 2.5f);
                music.PlayAmbience(next.ambience, 2f);
            }
            if (move)
            {
                hud.HideDialogue();
                yield return hud.FadeTo(1f, 0.55f);
                Enter(next.id, string.IsNullOrEmpty(node.shot) ? "wide" : node.shot, true);
                yield return new WaitForSeconds(0.15f);
            }
            chapter = next.id;
            hud.ShowChapter($"Сцена {next.number} из {graph.Chapters.Count} · {next.title}");
            if (move) yield return hud.FadeTo(0f, 0.8f);
            Present(node);
        }

        void Present(StoryNode node)
        {
            phase = Phase.Story;
            if (!string.IsNullOrEmpty(node.goal)) hud.SetGoal(node.goal);
            if (location != null)
            {
                foreach (string id in StoryState.Split(node.show))
                {
                    Character shown = location.Character(id);
                    if (shown != null) shown.Show();
                }
                if (!string.IsNullOrEmpty(node.cue))
                {
                    location.Play(node.cue);
                    Sound(node.cue);
                }
                if (!string.IsNullOrEmpty(node.shot))
                {
                    CameraShot shot = location.Shot(node.shot);
                    if (shot != null) shotCamera.MoveTo(shot.transform, shot.Fov);
                }
            }

            if (!string.IsNullOrEmpty(node.sound)) Sound(node.sound);
            if (music != null && !string.IsNullOrEmpty(node.music)) music.PlayMusic(node.music, 2f);

            StoryCharacter info = graph.Character(node.speaker);
            float voiceLength = voice != null ? voice.Play(node.id) : 0f;
            Character actor = FindActor(node.speaker);
            if (actor != null) actor.Talk(voiceLength > 0f ? voiceLength : 0.6f + node.text.Length / 38f);

            bool hasTask = !string.IsNullOrEmpty(node.task);
            choicesPending = node.choices.Length > 0;
            hud.ShowLine(info != null ? info.name : "", info != null ? Hex(info.color) : Color.white, node.text, !hasTask && !choicesPending);
            if (hasTask) BeginTask(node.task);
        }

        void ShowChoices()
        {
            choiceList.Clear();
            choiceTexts.Clear();
            foreach (StoryChoice choice in runner.Choices())
            {
                choiceList.Add(choice);
                choiceTexts.Add(choice.text);
            }
            hud.ShowChoices(choiceTexts, index =>
            {
                choicesPending = false;
                if (voice != null) voice.Stop();
                if (sounds != null) sounds.PlayUi("ui_choice");
                runner.Choose(choiceList[index]);
            });
        }

        void OnEnded(StoryNode node, StoryEnding ending)
        {
            phase = Phase.Ending;
            choicesPending = false;
            if (location != null && !string.IsNullOrEmpty(node.cue))
            {
                location.Play(node.cue);
                Sound(node.cue);
            }
            Progress.Unlock(ending.id);
            StartCoroutine(EndingRoutine(ending));
        }

        IEnumerator EndingRoutine(StoryEnding ending)
        {
            hud.HideDialogue();
            if (music != null) music.PlayMusic(ending.music, 3f);
            yield return new WaitForSeconds(1.4f);
            if (!string.IsNullOrEmpty(ending.sound)) Sound(ending.sound);
            var titles = new List<string>();
            var found = new List<bool>();
            foreach (StoryEnding item in graph.Endings)
            {
                titles.Add(item.title);
                found.Add(Progress.Has(item.id));
            }
            hud.ShowEnding(ending.title, ending.text, titles, found);
        }

        // ---------- Локации ----------

        void Enter(string id, string shotName, bool cut)
        {
            location = null;
            foreach (Location place in locations)
            {
                bool active = place.Id == id;
                place.gameObject.SetActive(active);
                if (active) location = place;
            }
            if (location == null) return;
            RenderSettings.fogDensity = location.FogDensity;
            CameraShot shot = location.Shot(shotName);
            if (shot == null) return;
            if (cut) shotCamera.CutTo(shot.transform, shot.Fov);
            else shotCamera.MoveTo(shot.transform, shot.Fov);
        }

        void ResetWorld()
        {
            if (task != null) task.Stop();
            task = null;
            caster.Accepting = false;
            caster.Clicking = false;
            SetHovered(null);
            chapter = null;
            choicesPending = false;
            if (voice != null) voice.Stop();
            if (sounds != null) sounds.SetLoop("draw", false);
            foreach (Location place in locations) place.ResetState();
            foreach (Character companion in companions) companion.ResetPresence();
        }

        Character FindActor(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            Character actor = location != null ? location.Character(id) : null;
            if (actor != null) return actor;
            foreach (Character companion in companions)
            {
                if (companion.Id == id) return companion;
            }
            return null;
        }

        // ---------- Задачи ----------

        void BeginTask(string id)
        {
            task = location != null ? location.Task(id) : null;
            if (task == null)
            {
                Debug.LogError($"[Quest] В локации {(location != null ? location.Id : "?")} нет задачи {id}");
                runner.Continue();
                return;
            }
            caster.Accepting = task.UsesSpells;
            caster.Clicking = task.UsesClicks;
            task.Begin(this);
        }

        void OnTaskCompleted()
        {
            if (task == null) return;
            task = null;
            caster.Accepting = false;
            caster.Clicking = false;
            SetHovered(null);
            hud.HideHint();
            hud.SetTimer(-1f);
            StartCoroutine(ContinueAfter(0.7f));
        }

        IEnumerator ContinueAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            runner.Continue();
        }

        void OnCast(Glyph glyph)
        {
            if (task == null || phase != Phase.Story) return;
            Sound(CastSound(glyph.Spell));
            task.OnSpell(glyph, FindTarget(glyph));
        }

        void OnClicked(Vector2 screen)
        {
            if (task == null || phase != Phase.Story) return;
            Hotspot spot = Raycast(screen);
            if (spot != null && IsTarget(spot)) task.OnClick(spot);
        }

        // Цель заклинания: предмет под центром знака, а если там пусто, ближайшая цель задачи рядом со знаком на экране.
        Hotspot FindTarget(Glyph glyph)
        {
            Hotspot direct = Raycast(glyph.Center);
            if (direct != null && IsTarget(direct)) return direct;
            Hotspot best = null;
            float bestDistance = Screen.height * 0.16f + glyph.Size * 0.5f;
            foreach (Hotspot spot in task.Targets)
            {
                Vector3 screen = View.WorldToScreenPoint(spot.Center);
                if (screen.z <= 0f) continue;
                float distance = Vector2.Distance(glyph.Center, screen);
                if (distance >= bestDistance) continue;
                best = spot;
                bestDistance = distance;
            }
            return best;
        }

        void UpdateHover()
        {
            if (caster.Drawing)
            {
                SetHovered(null);
                return;
            }
            Hotspot spot = Raycast(Input.mousePosition);
            if (spot != null && !IsTarget(spot)) spot = null;
            SetHovered(spot);
            if (spot != null) hud.ShowTooltip(spot.Label, Input.mousePosition);
        }

        void SetHovered(Hotspot spot)
        {
            if (hovered == spot) return;
            if (hovered != null) hovered.Hovered = false;
            hovered = spot;
            if (hovered != null) hovered.Hovered = true;
            else hud.HideTooltip();
        }

        bool IsTarget(Hotspot spot)
        {
            if (task == null) return false;
            foreach (Hotspot target in task.Targets)
            {
                if (target == spot) return true;
            }
            return false;
        }

        Hotspot Raycast(Vector2 screen)
        {
            Ray ray = View.ScreenPointToRay(screen);
            return Physics.Raycast(ray, out RaycastHit hit, 80f) ? hit.collider.GetComponentInParent<Hotspot>() : null;
        }

        // ---------- IQuestContext ----------

        public void ShowHint(Spell spell, string title, string text) => hud.ShowHint(spell, title, text);

        public void HideHint() => hud.HideHint();

        public void Toast(string text) => hud.Toast(text);

        public void SetTimer(float fraction) => hud.SetTimer(fraction);

        public void Shake(float strength) => shotCamera.Shake(strength);

        public void Sound(string id)
        {
            if (sounds != null) sounds.Play(id);
        }

        public void Burst(Vector3 position, Color color)
        {
            if (burst == null) return;
            burst.transform.position = position;
            ParticleSystem.MainModule main = burst.main;
            main.startColor = color;
            burst.Emit(40);
        }

        // ---------- Детали ----------

        void ToggleMenu(bool open)
        {
            Time.timeScale = open ? 0f : 1f;
            AudioListener.pause = open;
            if (sounds != null) sounds.PlayUi("ui_menu");
        }

        static string CastSound(Spell spell)
        {
            switch (spell)
            {
                case Spell.Light: return "cast_light";
                case Spell.Push: return "cast_push";
                case Spell.Shield: return "cast_shield";
                default: return "cast_fail";
            }
        }

        static bool AdvancePressed()
        {
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) return true;
            if (!Input.GetMouseButtonDown(0)) return false;
            EventSystem events = EventSystem.current;
            if (events == null) return true;
            if (Input.touchCount > 0) return !events.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            return !events.IsPointerOverGameObject();
        }

        static Color Hex(string rgb) => ColorUtility.TryParseHtmlString("#" + rgb, out Color color) ? color : Color.white;
    }
}
