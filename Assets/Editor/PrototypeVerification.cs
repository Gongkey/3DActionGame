using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace NeonArcade.Editor
{
    // 에디터 전용 통합 검사: 실제 Play 모드에서 물리 접촉과 Input System 입력을 검증한다.
    [InitializeOnLoad]
    public static class PrototypeVerification
    {
        static IEnumerator routine;
        static readonly List<string> results = new List<string>();
        static Keyboard keyboard;
        static KeyboardState desiredKeys;
        static double started;
        static PrototypeVerification()
        {
            if (SessionState.GetBool("RainbowVerification", false)) EditorApplication.playModeStateChanged += OnPlay;
        }
        public static void RunBeamKeys()
        {
            SessionState.SetBool("VerifyBeamKeys",true);
            Run();
        }
        static IEnumerator BeamKeyTests()
        {
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            Application.runInBackground=true;
            var wait=Frames(8);while(wait.MoveNext())yield return null;
            GamePlayButton("DestroyBlocks").onClick.Invoke();
            wait=Frames(8);while(wait.MoveNext())yield return null;
            wait=DestroyBlocksTests(true);while(wait.MoveNext())yield return null;
        }
        public static void RunHardMotion()
        {
            SessionState.SetBool("VerifyHardMotion",true);
            Run();
        }
        public static void Run()
        {
            foreach (string action in new[]{"Fire","Bomb","Red","Blue","Yellow","Green","Purple"})
            {
                string key = "DestroyBlocks."+action;
                SessionState.SetString("VerificationBackup."+key,PlayerPrefs.GetString(key,""));
                PlayerPrefs.SetString(key,action=="Bomb"?"Mouse right":action=="Fire"?"Mouse left":"Digit"+(1+Array.IndexOf(new[]{"Red","Blue","Yellow","Green","Purple"},action)));
            }
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
            SessionState.SetBool("RainbowVerification", true);
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            EditorApplication.isPlaying = true;
        }
        static void OnPlay(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            started = EditorApplication.timeSinceStartup;
            routine = SessionState.GetBool("VerifyBeamKeys",false) ? BeamKeyTests() : SessionState.GetBool("VerifyHardMotion",false) ? HardMotion() : Tests();
            SessionState.SetBool("VerifyBeamKeys",false);
            SessionState.SetBool("VerifyHardMotion",false);
            EditorApplication.update += Step;
        }
        static void Step()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - started > 210) throw new Exception("Verification timeout");
                if (routine.MoveNext()) return;
                Complete(true, "");
            }
            catch (Exception e) { Complete(false, e.ToString()); }
        }
        static void Complete(bool passed, string error)
        {
            EditorApplication.update -= Step;
            SessionState.SetBool("RainbowVerification", false);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.onBeforeUpdate -= FeedInput;
            foreach (string action in new[]{"Fire","Bomb","Red","Blue","Yellow","Green","Purple"})
            {
                string key="DestroyBlocks."+action;
                string saved=SessionState.GetString("VerificationBackup."+key,"");
                if(saved.Length==0) PlayerPrefs.DeleteKey(key); else PlayerPrefs.SetString(key,saved);
            }
            PlayerPrefs.Save();
            if (!passed) results.Add("FAIL: " + error);
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/PrototypeVerification.txt", results);
            Debug.Log((passed ? "PROTOTYPE_TESTS_PASSED" : "PROTOTYPE_TESTS_FAILED") + "\n" + string.Join("\n", results));
            EditorApplication.Exit(passed ? 0 : 1);
        }
        static void Check(bool value, string label)
        {
            if (!value) throw new Exception(label);
            results.Add("PASS: " + label);
        }
        static IEnumerator Frames(int count)
        {
            int end = Time.frameCount + count;
            while (Time.frameCount < end) yield return null;
        }
        static IEnumerator Seconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }
        static IEnumerator PhysicsSeconds(float seconds)
        {
            float end=Time.fixedTime+seconds;
            while(Time.fixedTime<end) yield return null;
        }
        static Button GamePlayButton(string gameName) =>
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None).SingleOrDefault(button =>
                button.name == gameName+" Play" && button.GetComponentInChildren<TMPro.TMP_Text>().text == "Play");

        static Button ActiveButton(string caption)
        {
            return Object.FindObjectsByType<Button>(FindObjectsSortMode.None).SingleOrDefault(button =>
                button.GetComponentsInChildren<TMPro.TMP_Text>().Any(label => label.text == caption));
        }
        static void FeedInput()
        {
            if (keyboard != null && InputState.currentUpdateType == InputUpdateType.Dynamic)
                InputSystem.QueueStateEvent(keyboard, desiredKeys);
        }
        static IEnumerator Until(Func<bool> ready, float timeout, string failure)
        {
            double limit = EditorApplication.timeSinceStartup + timeout;
            while (!ready())
            {
                if (EditorApplication.timeSinceStartup >= limit) throw new Exception(failure);
                yield return null;
            }
        }

        static void PlaceBlock(DestroyBlocksBlock block, float x, float z)
        {
            var body = block.GetComponent<Rigidbody>();
            var position = new Vector3(x, body.position.y, z);
            body.position = position;
            block.transform.position = position;
            Physics.SyncTransforms();
        }

        static void CheckBlockSpacing(DestroyBlocksBlock[] blocks)
        {
            for (int i = 0; i < blocks.Length; i++)
            for (int j = 0; j < i; j++)
            {
                var a = blocks[i].GetComponent<BoxCollider>();
                var b = blocks[j].GetComponent<BoxCollider>();
                if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation,
                    b, b.transform.position, b.transform.rotation, out _, out float depth) && depth > .002f)
                    throw new Exception($"Tier {blocks[i].Tier} and tier {blocks[j].Tier} boxes overlap by {depth:F6} at {a.transform.position:F3} and {b.transform.position:F3}");
            }
        }

        static IEnumerator LateWaveTest()
        {
            var fixture = new GameObject("Late wave verification");
            var spawner = fixture.AddComponent<DestroyBlocksSpawner>();
            var originalRandom = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(8125);
                spawner.Initialize(8, 90, 60, null, null);
                spawner.Tick(240);
                int opening = fixture.GetComponentsInChildren<DestroyBlocksBlock>().Length;
                spawner.Tick(240.57f);
                Check(opening == 2 && fixture.GetComponentsInChildren<DestroyBlocksBlock>().Length == opening,
                    "Late waves respect the minimum time between spawns");
                spawner.Tick(240.6f);
                var blocks = fixture.GetComponentsInChildren<DestroyBlocksBlock>();
                Check(blocks.Length == opening + 1 && blocks.GroupBy(b=>b.ColorIndex).All(group=>group.First().Remaining<=30 && group.Skip(1).All(b=>b.Remaining>=100 && b.Remaining<=1000)), "Late waves arrive faster, carry values of 100 to 1000 and include larger blocks");
                CheckBlockSpacing(blocks);
                float until = Time.fixedTime + .65f;
                while (Time.fixedTime < until)
                {

                    yield return null;
                }
                Check(blocks.All(b => b.GetComponent<Rigidbody>().position.z < 89 && Quaternion.Angle(b.transform.rotation, Quaternion.identity) > 1),
                    "Numbered cubes roll toward the player at their own speeds");
                foreach (var block in blocks) block.ConsumeImpact();
                spawner.Tick(3600);
                spawner.Tick(3600.4f);
                Check(fixture.GetComponentsInChildren<DestroyBlocksBlock>().Count(b => b.GetComponent<Collider>().enabled) == 2,
                    "Waves still spawn after an hour and arrive faster than at four minutes");
            }
            finally
            {
                spawner.Stop();
                Object.Destroy(fixture);
                UnityEngine.Random.state = originalRandom;
            }
        }

        static IEnumerator MotionTests()
        {
            var fixture = new GameObject("Block motion verification");
            var originalRandom = UnityEngine.Random.state;
            try
            {
                // Widely separated spawn positions let each body reach its own speed before the collision cases.
                UnityEngine.Random.InitState(834);
                var starts = new Dictionary<DestroyBlocksBlock, Vector3>();
                var early = new List<DestroyBlocksBlock>();
                var late = new List<DestroyBlocksBlock>();
                for (int wave = 0; wave < 9; wave++)
                {
                    var root = new GameObject("Sample wave");
                    root.transform.SetParent(fixture.transform);
                    var spawner = root.AddComponent<DestroyBlocksSpawner>();
                    spawner.Initialize(1200, 100 + wave * 10, 50, null, null);
                    bool atCap = wave == 8;
                    for (int tick = 0; tick < (atCap ? 47 : 7); tick++)
                        spawner.Tick(atCap ? 240f + tick : tick * 2.4f);
                    var waveBlocks = root.GetComponentsInChildren<DestroyBlocksBlock>();
                    for (int i = 0; i < waveBlocks.Length; i++)
                    {
                        var b = waveBlocks[i];
                        PlaceBlock(b, 14 * i - 400, 100 + wave * 10);
                        (atCap ? late : early).Add(b);
                        starts.Add(b, b.GetComponent<Rigidbody>().position);
                    }
                }
                float start = Time.fixedTime;
                var wait = PhysicsSeconds(.5f); while (wait.MoveNext()) yield return null;
                float duration = Time.fixedTime - start;
                Vector3 Velocity(DestroyBlocksBlock b) => (b.GetComponent<Rigidbody>().position - starts[b]) / duration;
                Check(early.Count(b => b.Bounces) * 2 == early.Count && late.Count(b => b.Bounces) * 2 == late.Count,
                    "Exactly half of both early and late spawns are wall-bouncing blocks");
                Check(late.Where(b => b.Bounces).All(b => Mathf.Abs(Velocity(b).x) > .1f),
                    "Each unobstructed bouncing block moves sideways");
                Check(late.Any(b => Mathf.Abs(b.transform.rotation.y) + Mathf.Abs(b.transform.rotation.z) > .08f),
                    "Waves contain cubes tumbling on multiple axes");

                var straight = late.Where(b => !b.Bounces);
                var fast = straight.Where(b => -Velocity(b).z > 4.5f).OrderBy(b => b.Tier).ToList();
                var normal = straight.Where(b => Mathf.Abs(-Velocity(b).z - 4.2f) < .12f).OrderBy(b => b.Tier).ToList();
                Check(Mathf.Approximately(DestroyBlocksBlock.SideForTier(1), 1.22f) &&
                    Mathf.Approximately(DestroyBlocksBlock.SideForTier(4),2.27f) && late.All(b => Mathf.Approximately(
                        b.transform.localScale.x, DestroyBlocksBlock.SideForTier(b.Tier))),
                    "The smallest cube retains its side length and high tiers use the expanded size curve");
                var rear = fast.First();
                var front = normal.First();
                PlaceBlock(front, 200, 75);
                PlaceBlock(rear, 200, 75.35f);
                wait = PhysicsSeconds(1.6f); while (wait.MoveNext()) yield return null;
                Check(rear.GetComponent<Rigidbody>().position.z < front.GetComponent<Rigidbody>().position.z &&
                    front.GetComponent<Rigidbody>().position.z < 70,
                    "A faster cube passes through a slower cube in the same lane");
            }
            finally
            {
                Object.Destroy(fixture);
                UnityEngine.Random.state = originalRandom;
            }
        }

        static IEnumerator DestroyBlocksTests(bool controlsOnly=false)
        {
            var mode = Object.FindFirstObjectByType<DestroyBlocksGame>();
            var play = ActiveButton("Start");
            Check(mode != null && !mode.IsRunning && play != null, "DestroyBlocks opens its Play screen with the simulation paused");
            Check(!play.interactable,"Start requires a difficulty");
            play.onClick.Invoke();
            Check(play.gameObject.activeInHierarchy && !mode.IsRunning,"Unselected difficulty blocks countdown");
            ActiveButton("Hard").onClick.Invoke();
            play.onClick.Invoke();
            var wait = Until(() => mode.IsRunning, 12, "DestroyBlocks Play did not start the game");
            while (wait.MoveNext()) yield return null;
            Check(mode.SelectedColor == 0 && mode.Health.Current == 300 && mode.Health.maxHealth == 300 &&
                mode.IsColorUnlocked(0) && mode.IsColorUnlocked(3) &&
                new[] { 1, 2, 4 }.All(c => !mode.IsColorUnlocked(c)) &&
                mode.AttackPower(0) == 1 && mode.AttackPower(3) == 1, "DestroyBlocks starts with 300 HP, red and blue only");
            int[] rewards = { 1, 3, 5, 10 };
            Check(Enumerable.Range(1, 4).Select(DestroyBlocksBlock.RewardForTier).SequenceEqual(rewards),
                "All four size tiers award the specified attack bonuses");

            var defender = Object.FindFirstObjectByType<DestroyBlocksPlayer>();
            var source = mode.GetComponent<DestroyBlocksSpawner>();
            var keysDevice = InputSystem.AddDevice<Keyboard>();
            var mouseDevice = InputSystem.AddDevice<Mouse>();
            InputSystem.EnableDevice(keysDevice);
            InputSystem.EnableDevice(mouseDevice);
            KeyboardState keys = default;
            MouseState mouse = default;
            bool singleFlick = false;
            Action feed = () =>
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                InputSystem.QueueStateEvent(keysDevice, keys);
                InputSystem.QueueStateEvent(mouseDevice, mouse);
                if (singleFlick) mouse.delta = Vector2.zero;
            };
            InputSystem.onBeforeUpdate += feed;
            IEnumerator SelectNextKey()
            {
                int[] order={0,3,1,2,4};
                int slot=(Array.IndexOf(order,mode.SelectedColor)+1)%order.Count(c=>mode.IsColorUnlocked(c));
                keys=new KeyboardState(new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5}[slot]);
                var delay=Frames(3);while(delay.MoveNext())yield return null;
                keys=default;
                delay=Frames(2);while(delay.MoveNext())yield return null;
            }
            void SelectBeam(int color)
            {
                mode.SelectColor(color);
                if (mode.SelectedColor != color) throw new Exception("Beam color is unavailable: " + color);
            }
            try
            {
                Vector3 start = defender.transform.position;
                keys = new KeyboardState(Key.D, Key.RightArrow, Key.Digit4);
                wait = PhysicsSeconds(.12f); while (wait.MoveNext()) yield return null;
                Check((defender.transform.position - start).sqrMagnitude < .001f && mode.SelectedColor == 0,
                    "Movement keys and the locked green key leave the capsule and beam unchanged");
                if (!controlsOnly)
                {
                singleFlick = true;
                mouse.delta = new Vector2(Screen.width * .08f, 0);
                wait = Until(() => defender.transform.position.x > start.x + .4f, 3, "Mouse delta did not move the capsule");
                while (wait.MoveNext()) yield return null;
                float stopX = defender.transform.position.x;
                float maxDrift = 0;
                float endStopCheck = Time.time + .4f;
                while (Time.time < endStopCheck)
                {
                    maxDrift = Mathf.Max(maxDrift, Mathf.Abs(defender.transform.position.x - stopX));
                    yield return null;
                }
                Check(maxDrift < .0001f, $"Single mouse flick moved {stopX-start.x:F4} units; maximum post-input drift over 0.4s: {maxDrift:F6}");
                singleFlick = false;
                }
                mouse = default;
                mouse.position = new Vector2(Screen.width * .5f,Screen.height * .5f);
                mouse.buttons = 1;
                wait=Frames(2);while(wait.MoveNext()) yield return null;
                mouse.buttons = 0;
                wait=Frames(2);while(wait.MoveNext()) yield return null;
                Check(mode.SelectedColor==0,"A left click outside the strip keeps the current beam");
                wait = SelectNextKey(); while (wait.MoveNext()) yield return null;
                Check(mode.SelectedColor == 3 && Mathf.Abs(defender.transform.position.z - start.z) < .01f &&
                    Vector3.Dot(defender.transform.forward, Vector3.forward) > .999f, "Mouse moves laterally and key 2 selects the blue forward beam");
                wait = SelectNextKey(); while (wait.MoveNext()) yield return null;
                Check(mode.SelectedColor == 0, "Key 1 selects red from blue");
                VerifyBeamStrip(mode);

                keys = new KeyboardState(Key.Escape);
                wait = Until(() => ActiveButton("RePlay") != null, 3, "Esc did not open the quit prompt");
                while (wait.MoveNext()) yield return null;
                keys = default;
                float pausedAt = mode.Elapsed;
                wait = Frames(5); while (wait.MoveNext()) yield return null;
                Check(ActiveButton("Resume") != null && mode.IsPaused && Time.timeScale == 0 && mode.Elapsed == pausedAt,
                    "English Yes/No prompt pauses destroyBlocks time");
                if(!controlsOnly) VerifyMusicVolume(mode.GetComponent<AudioSource>(), mode.GetComponentInChildren<Canvas>().transform.root);
                var pausedMusic = mode.GetComponent<AudioSource>();
                int pausedSample = pausedMusic.timeSamples;
                var gear=ActiveButton("Settings");
                gear.onClick.Invoke();
                var settings=mode.GetComponentsInChildren<Transform>().Single(t=>t.name=="Control Settings");
                Button Binding(string caption)=>settings.GetComponentsInChildren<Button>()
                    .Last(b=>b.name==caption);
                Check(!pausedMusic.isPlaying && pausedMusic.timeSamples==pausedSample,"DestroyBlocks music stays paused in settings");
                void BeginBinding(string caption) => ExecuteEvents.Execute(Binding(caption).gameObject,
                    new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);
                BeginBinding("2");
                Check(Binding("2").GetComponentInChildren<TMPro.TMP_Text>().text=="","Binding clears on left click");
                keys=new KeyboardState(Key.Digit1);
                wait=Frames(3);while(wait.MoveNext())yield return null;
                Check(Binding("2").GetComponentInChildren<TMPro.TMP_Text>().text=="","Duplicate color key rejected");
                wait=Frames(2);while(wait.MoveNext())yield return null;
                keys=new KeyboardState(Key.Z);
                wait=Until(()=>settings.GetComponentsInChildren<Button>().Any(b=>b.name=="Z"),3,"Keyboard rebinding did not save");
                while(wait.MoveNext())yield return null;
                keys=default; mouse=default;
                settings.Find("Save").GetComponent<Button>().onClick.Invoke();
                ActiveButton("Resume").onClick.Invoke();
                wait = Frames(3); while (wait.MoveNext()) yield return null;
                Check(ActiveButton("RePlay") == null && !mode.IsPaused && mode.Elapsed > pausedAt,
                    "No resumes the same running round");

                if(!controlsOnly) Check(pausedMusic.isPlaying && pausedMusic.timeSamples>=pausedSample,"DestroyBlocks resumes the paused track");
                int oldSelection=mode.SelectedColor;
                keys=new KeyboardState(Key.Z);
                wait=Until(()=>mode.SelectedColor!=oldSelection,2,"The newly assigned key did not select blue");
                while(wait.MoveNext())yield return null;
                keys=default;
                Check(mode.GetComponentInChildren<DestroyBlocksHUD>().transform.Find("Beam Selection").GetComponentsInChildren<Button>().Length==0,"Beam strip has no clickable color buttons");
                keys=new KeyboardState(Key.Digit1);
                wait=Until(()=>mode.SelectedColor==0,2,"Digit1 did not select red");while(wait.MoveNext())yield return null;
                keys=new KeyboardState(Key.Escape);
                wait=Until(()=>ActiveButton("RePlay")!=null,2,"Could not reopen settings");
                while(wait.MoveNext())yield return null;
                keys=default;
                ActiveButton("Settings").onClick.Invoke();
                settings=mode.GetComponentsInChildren<Transform>().Single(t=>t.name=="Control Settings");
                Capture("Logs/DestroyBlocksControlSettings.png",Camera.main,Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None));
                BeginBinding("Z");
                wait=Frames(2);while(wait.MoveNext())yield return null;
                mouse=new MouseState{position=Vector2.zero,buttons=1};
                wait=Frames(2);while(wait.MoveNext())yield return null;
                mouse=default;
                wait=Frames(3);while(wait.MoveNext())yield return null;
                Check(Binding("Z").GetComponentInChildren<TMPro.TMP_Text>().text=="Z","Outside click restores previous key");
                BeginBinding("Z");
                keys=new KeyboardState(Key.LeftShift,Key.Digit2);
                wait=Until(()=>settings.GetComponentsInChildren<Button>().Any(b=>b.name=="2"),3,"Shift+2 did not bind digit 2");while(wait.MoveNext())yield return null;
                keys=default;
                settings.Find("Save").GetComponent<Button>().onClick.Invoke();
                ActiveButton("Resume").onClick.Invoke();
                wait=Frames(2);while(wait.MoveNext())yield return null;
                if(controlsOnly)yield break;
                var initialPair = source.GetComponentsInChildren<DestroyBlocksBlock>().Take(2).ToArray();
                for (int t = 3; t <= 9; t += 3) source.Tick(t);
                var opening = source.GetComponentsInChildren<DestroyBlocksBlock>();
                Check(initialPair.Length == 2 && opening.All(b => (b.ColorIndex == 0 || b.ColorIndex == 3) && b.Remaining >= 1 && b.Remaining <= (initialPair.Contains(b) ? 30 : 15)),
                    "Opening red and blue blocks start at up to 30; subsequent opening blocks are at most 15");
                var pair = opening.GroupBy(b => b.ColorIndex).Where(g => g.Count() >= 2)
                    .OrderByDescending(g => g.Any(b => !b.Bounces)).First();
                var block = pair.OrderBy(b => b.Bounces).First();
                var follower = pair.First(b => b != block);
                var boss = mode.Boss;
                var bossBounds = boss.GetComponent<BoxCollider>().bounds;
                Check(bossBounds.size == new Vector3(16,11,16) && Mathf.Approximately(bossBounds.min.y,0) && boss.GetComponent<Renderer>().bounds.size == bossBounds.size,
                    "Boss mesh and collider measure 16 by 11 by 16 and sit on the floor");
                var leftWall = GameObject.Find("Left Wall").GetComponent<Renderer>().bounds;
                var rightWall = GameObject.Find("Right Wall").GetComponent<Renderer>().bounds;
                Check(Mathf.Abs(bossBounds.min.x-leftWall.max.x)<.001f && Mathf.Abs(bossBounds.max.x-rightWall.min.x)<.001f,
                    "Both boss faces meet the inner corridor walls");
                Check(boss.Remaining == 10000 && mode.IsColorUnlocked(boss.ColorIndex) &&
                    opening.All(b => bossBounds.min.z > b.GetComponent<BoxCollider>().bounds.max.z &&
                        bossBounds.size.x > 2 * b.transform.localScale.x),
                    "The 10000-point giant cube stands behind the rolling blocks and starts in an available color");
                int color = block.ColorIndex, other = color == 0 ? 3 : 0;

                PlaceBlock(block, defender.transform.position.x, start.z + 8);
                PlaceBlock(follower, defender.transform.position.x, start.z + 9);
                int shieldedValue = follower.Remaining;
                int bonus = rewards[block.Tier - 1];
                int initial = block.Remaining;
                SelectBeam(other);
                mouse.buttons = 1;
                wait = Until(() => block.Remaining > initial, 3, "Mismatched beam did not register");
                while (wait.MoveNext()) yield return null;
                var numberProperties = new MaterialPropertyBlock();
                block.GetComponent<MeshRenderer>().GetPropertyBlock(numberProperties);
                var warningFlame = block.GetComponent<DestroyBlocksBlockFlame>();
                Check(block.IsOvercharged && numberProperties.GetFloat("_NumberOverload") == 1 && warningFlame != null && warningFlame.enabled,
                    "A wrong hit lights the numeral red and starts the short flame");
                Check(follower.Remaining == shieldedValue, "Only the front rolling block receives a beam tick");
                Check(boss.Remaining == 10000, "A rolling block in the beam path shields the giant cube");
                Capture("Logs/DestroyBlocksWrongHit.png", Camera.main, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None));
                mouse = default;
                wait = Frames(2); while (wait.MoveNext()) yield return null;
                int stoppedAt = block.Remaining;
                wait = Seconds(.33f); while (wait.MoveNext()) yield return null;
                Check(block.Remaining == stoppedAt && !block.IsOvercharged && !warningFlame.enabled,
                    "Releasing the beam stops growth and the wrong-hit effect expires");

                PlaceBlock(block, defender.transform.position.x, start.z + 7);
                SelectBeam(color);
                mouse.buttons = 1;
                wait = Until(() => block.Remaining < stoppedAt, 3, "Matching beam did not reduce the number");
                while (wait.MoveNext()) yield return null;
                Capture("Logs/DestroyBlocksGameplay.png", Camera.main, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None));
                mouse = default;
                block.ApplyBeam(color, block.Remaining);
                Check(mode.DestroyedBlocks == 1 && mode.AttackPower(color) == 1 + bonus && mode.AttackPower(other) == 1 &&
                    Object.FindFirstObjectByType<TileEffectPopup>() != null, "Breaking a block awards its own color and shows the NeonArcade neon reward popup");

                wait = Frames(2); while (wait.MoveNext()) yield return null;
                int impact = follower.Remaining;
                int hp = mode.Health.Current;
                PlaceBlock(follower, defender.transform.position.x > 0 ? -5 : 5, start.z + .55f);
                wait = Until(() => follower.IsHoming, 3, "Block did not track at the player line");
                while (wait.MoveNext()) yield return null;
                wait = Until(() => mode.Health.Current < hp, 5, "Tracking block never contacted the player");
                while (wait.MoveNext()) yield return null;
                var hud = Object.FindFirstObjectByType<DestroyBlocksHUD>();
                Check(mode.Health.Current == hp - impact && mode.AttackPower(color) == 1 + bonus &&
                    mode.AttackPower(other) == 1 && hud.HealthLossSegments > 0,
                    "A tracking hit subtracts its remaining number from HP while preserving attack power, with a lost-health segment");

                int impactTick = Mathf.FloorToInt(mode.Elapsed/5);
                int[] newColors = { 1, 2, 4 };
                int[] milestones = { 10, 30, 60 };
                for (int i = 0; i < milestones.Length; i++)
                {
                    int nextColor = newColors[i];
                    Check(!DestroyBlocksGame.IsColorUnlocked(nextColor, milestones[i] - .01f), "Color remains locked up to " + milestones[i] + "s");
                    // Jump between milestones, then let normal Update publish the unlock, HUD and next wave.
                    typeof(DestroyBlocksGame).GetProperty(nameof(mode.Elapsed)).SetValue(mode, (float)milestones[i]);
                    keys = default;
                    wait = Frames(3); while (wait.MoveNext()) yield return null;
                    SelectBeam(i == 0 ? 3 : newColors[i - 1]);
                    wait = SelectNextKey(); while (wait.MoveNext()) yield return null;
                    if(i==0) Check(mode.Health.Current==Mathf.Min(300,hp-impact+10*(Mathf.FloorToInt(mode.Elapsed/5)-impactTick)),"Five-second regeneration restores ten HP per tick up to 300");
                    Check(mode.IsColorUnlocked(nextColor) && mode.SelectedColor == nextColor && mode.AttackPower(nextColor) == 1,
                        "A new beam appears with power one at " + milestones[i] + "s");
                    wait = Until(() => source.GetComponentsInChildren<DestroyBlocksBlock>().Any(b => b.ColorIndex == nextColor),
                        5, "No matching block appeared for the beam unlocked at " + milestones[i] + "s");
                    while (wait.MoveNext()) yield return null;
                }
                wait = SelectNextKey(); while (wait.MoveNext()) yield return null;
                Check(mode.SelectedColor == 0, "The strip switches from purple to red after all five colors unlock");
                VerifyBeamStrip(mode);

                var lethal = source.GetComponentsInChildren<DestroyBlocksBlock>().First(b => b.GetComponent<BoxCollider>().enabled);
                lethal.ApplyBeam((lethal.ColorIndex + 1) % 5, 300);
                PlaceBlock(lethal, defender.transform.position.x, start.z + .15f);
                wait = Until(() => !mode.IsRunning, 3, "Zero HP did not end destroyBlocks");
                while (wait.MoveNext()) yield return null;
                Check(mode.Health.Current == 0 && !mode.Cleared && ActiveButton("Restart") != null && ActiveButton("RePlay") != null,
                    "Lethal block damage ends the game and opens the result menu");

                keys = default;
                ActiveButton("Restart").onClick.Invoke();
                wait = Until(() => mode == null && Object.FindFirstObjectByType<DestroyBlocksGame>()?.IsRunning == true,
                    12, "DestroyBlocks restart did not load a new round");
                while (wait.MoveNext()) yield return null;
                mode = Object.FindFirstObjectByType<DestroyBlocksGame>();
                defender = Object.FindFirstObjectByType<DestroyBlocksPlayer>();
                Check(mode.Health.Current == 300 && mode.DestroyedBlocks == 0 && mode.SelectedColor == 0 &&
                    !mode.IsColorUnlocked(4), "Restart restores health and the opening two-color loadout");

                wait = Until(() => Object.FindFirstObjectByType<DestroyBlocksFire>() != null, 12, "First independent fire did not spawn");
                while (wait.MoveNext()) yield return null;
                var fire = Object.FindFirstObjectByType<DestroyBlocksFire>();
                Vector3 fireStart = fire.GetComponent<Rigidbody>().position;
                wait = PhysicsSeconds(.16f); while (wait.MoveNext()) yield return null;
                Vector3 fireNow = fire.GetComponent<Rigidbody>().position;
                Check(Mathf.Abs(fireNow.x - fireStart.x) < .01f && fireNow.z < fireStart.z &&
                    !fire.GetComponent<Collider>().isTrigger, $"Independent fire travels straight through the beam from {fireStart} to {fireNow}");
                fire.ApplyBeam((fire.ColorIndex+1)%5,99);
                Check(fire.transform.localScale==Vector3.one,"Wrong beam leaves flame unchanged");
                fire.ApplyBeam(fire.ColorIndex,1);
                Check(fire.transform.localScale.x<1f,"Matching beam shrinks flame");
                MoveFire(fire, -6, defender.transform.position.z + .06f);
                wait = Until(() => fire == null || !fire.gameObject.activeInHierarchy, 3, "Missed fire stayed on the player's line");
                while (wait.MoveNext()) yield return null;
                Check(mode.IsRunning && mode.Health.Current == 300, "Missed fire disappears without homing or causing damage");
                wait = Until(() => Object.FindFirstObjectByType<DestroyBlocksFire>() != null, 13, "Second independent fire did not spawn");
                while (wait.MoveNext()) yield return null;
                fire = Object.FindFirstObjectByType<DestroyBlocksFire>();
                MoveFire(fire, defender.transform.position.x, defender.transform.position.z + .05f);
                wait = Until(() => !mode.IsRunning, 3, "Fire contact did not end destroyBlocks immediately");
                while (wait.MoveNext()) yield return null;
                var burning = defender.transform.Find("Capsule fire");
                Check(mode.Burned && mode.Health.Current==0 && burning!=null && ActiveButton("Restart")==null,
                    "Fire contact ends play immediately and ignites the capsule before the result");
                float flameHeight=burning.localScale.y;
                wait=Seconds(.25f);while(wait.MoveNext())yield return null;
                Check(burning.localScale.y>flameHeight,"Capsule flames rise during burn");
                wait=Until(()=>ActiveButton("Restart")!=null && burning==null,3,"Fire result did not open after burn");
                while(wait.MoveNext())yield return null;
                Check(ActiveButton("Exit")!=null && ActiveButton("RePlay")!=null,"Fire defeat offers the result controls after the burn");
                Check(!mode.Cleared && mode.Boss.Remaining > 0, "Fire defeat with the giant cube intact does not award a clear");

                wait = LateWaveTest(); while (wait.MoveNext()) yield return null;
                ActiveButton("Restart").onClick.Invoke();
                wait = Until(() => mode == null && Object.FindFirstObjectByType<DestroyBlocksGame>()?.IsRunning == true,
                    12, "DestroyBlocks did not restart after the fire defeat");
                while (wait.MoveNext()) yield return null;
                mode = Object.FindFirstObjectByType<DestroyBlocksGame>();
                wait = BossVictoryTest(mode, (color, hold) =>
                {
                    SelectBeam(color);
                    mouse.buttons = (ushort)(hold ? 1 : 0);
                });
                while (wait.MoveNext()) yield return null;
                mouse = default;
                keys = default;
                ActiveButton("Restart").onClick.Invoke();
                wait = Until(() => mode == null && Object.FindFirstObjectByType<DestroyBlocksGame>()?.IsRunning == true,
                    12, "DestroyBlocks did not restart after winning");
                while (wait.MoveNext()) yield return null;
                mode = Object.FindFirstObjectByType<DestroyBlocksGame>();
                Check(!mode.Cleared && mode.Boss.Remaining == 10000 && mode.DestroyedBlocks == 0 &&
                    mode.Health.Current == 300 && !mode.IsColorUnlocked(4), "Restart after clear resets the boss, colors, player and score");
                wait = BombTests(mode, state => mouse = state);
                while (wait.MoveNext()) yield return null;
                mode.HitFire();
                wait = MotionTests(); while (wait.MoveNext()) yield return null;
                ActiveButton("Exit").onClick.Invoke();
                wait = Until(() => GamePlayButton("DestroyBlocks") != null, 12, "Result menu did not reopen the selector");
                while (wait.MoveNext()) yield return null;
                GamePlayButton("DestroyBlocks").onClick.Invoke();
                wait = Until(() => Object.FindFirstObjectByType<DestroyBlocksGame>() != null && ActiveButton("Start") != null, 12, "DestroyBlocks did not reopen");
                while (wait.MoveNext()) yield return null;
                ActiveButton("Hard").onClick.Invoke();
            ActiveButton("Start").onClick.Invoke();
                keys = new KeyboardState(Key.Escape);
                wait = Until(() => ActiveButton("RePlay") != null, 3, "Esc was ignored during countdown");
                while (wait.MoveNext()) yield return null;
                keys = default;
                var pausedMenu = Object.FindFirstObjectByType<DestroyBlocksMenu>();
                var pausedDifficulty = pausedMenu.transform.Find("DestroyBlocks Menu/Quit Confirmation/Dialog/Difficulty").GetComponent<TMPro.TMP_Text>();
                Check(pausedDifficulty.text == "Hard" && pausedDifficulty.color == Color.red, "Esc shows the active Hard difficulty in red");
                ActiveButton("RePlay").onClick.Invoke();
                wait = Until(() => pausedMenu == null && ActiveButton("Start") != null, 12, "RePlay did not reopen difficulty selection");
                while (wait.MoveNext()) yield return null;
                Check(!ActiveButton("Start").interactable && Time.timeScale == 1, "RePlay resets the round and requires a fresh difficulty choice");
                ActiveButton("Back").onClick.Invoke();
                wait = Until(() => GamePlayButton("PushRunning") != null, 12, "Yes did not return to game selection");
                while (wait.MoveNext()) yield return null;
                Check(Time.timeScale == 1, "Yes restores time when leaving for game selection");
            }
            finally
            {
                InputSystem.onBeforeUpdate -= feed;
                InputSystem.RemoveDevice(keysDevice);
                InputSystem.RemoveDevice(mouseDevice);
            }
        }

        static void VerifyMusicVolume(AudioSource music, Transform root)
        {
            var gear = root.GetComponentsInChildren<Button>(true).First(b => b.name=="Settings" &&
                (b.transform.parent.name=="Dialog"));
            var menu=gear.transform.parent.parent.gameObject;
            bool wasOpen=menu.activeSelf;
            menu.SetActive(true);
            var gearRect=(RectTransform)gear.transform;
            var dialog=(RectTransform)gearRect.parent;
            Check(dialog.rect.width==820 && gearRect.anchorMax==Vector2.one && gearRect.anchorMin==Vector2.one &&
                dialog.rect.Contains(dialog.InverseTransformPoint(gearRect.position)), "Settings gear sits inside the widened dialog at top right");
            gear.onClick.Invoke();
            var panel=menu.transform.Find("Control Settings");
            var row = panel.GetComponentsInChildren<RectTransform>(true).Single(r => r.name == "Music Volume");
            const string key = "Gameplay.MusicPercent";
            bool existed = PlayerPrefs.HasKey(key);
            const string effectsKey = "Gameplay.EffectsPercent";
            bool hadEffects = PlayerPrefs.HasKey(effectsKey);
            int effects = PlayerPrefs.GetInt(effectsKey,100);
            int effectStep = effects>=10 ? -10 : 10;
            int original = Mathf.RoundToInt(music.volume * 200);
            bool increase = original == 0;
            var first = row.Find(increase ? "+" : "−").GetComponent<Button>();
            try
            {
                first.onClick.Invoke();
                int expected = Mathf.Clamp(original + (increase ? 10 : -10), 0, 100);
                Check(Mathf.RoundToInt(music.volume * 200)==original && PlayerPrefs.GetInt(key,original)==original,"Music edits await Save");
                panel.Find("Back").GetComponent<Button>().onClick.Invoke();
                gear.onClick.Invoke();
                panel=menu.GetComponentsInChildren<Transform>().Single(t=>t.name=="Control Settings");
                row=panel.GetComponentsInChildren<RectTransform>().Single(r=>r.name=="Music Volume");
                Check(row.Find("Level").GetComponent<TMPro.TMP_Text>().text.Contains(original+"%"),"Back discards music edits");
                row.Find(increase ? "+" : "−").GetComponent<Button>().onClick.Invoke();
                var effectRow=panel.GetComponentsInChildren<RectTransform>().Single(r=>r.name=="Effects Volume");
                effectRow.Find(effectStep<0?"−":"+").GetComponent<Button>().onClick.Invoke();
                Check(PlayerPrefs.GetInt(effectsKey,100)==effects,"Effects edits await Save");
                panel.Find("Save").GetComponent<Button>().onClick.Invoke();
                Check(PlayerPrefs.GetInt(effectsKey)==effects+effectStep,"Save applies the independent effects volume");
                var mode=Object.FindFirstObjectByType<DestroyBlocksGame>();
                if(mode!=null)
                {
                    Check(Mathf.Approximately(mode.transform.Find("Sound Effects").GetComponent<AudioSource>().volume,(effects+effectStep)/100f)
                        && Mathf.Approximately(mode.GetComponentInChildren<DestroyBlocksPlayer>().GetComponentInChildren<AudioSource>().volume,.03f*(effects+effectStep)/100f),"Effects setting scales the beam and one-shots together");
                    foreach(var clip in new[]{"BlockBreak","GiantBreak","BombPickup","BombThrow","BombBlast","BlockImpact","FireBurn"})
                        Check(Resources.Load<AudioClip>("Audio/"+clip)!=null,clip+" is packaged for playback");
                }
                Check(Mathf.RoundToInt(music.volume * 200)==expected && PlayerPrefs.GetInt(key)==expected,"Save applies music");
            }
            finally
            {
                if(hadEffects) PlayerPrefs.SetInt(effectsKey,effects);
                else PlayerPrefs.DeleteKey(effectsKey);
                music.volume=original/200f;
                menu.SetActive(wasOpen);
                if (existed) PlayerPrefs.SetInt(key, original);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        static void VerifyBeamStrip(DestroyBlocksGame game)
        {
            var hud = game.GetComponentInChildren<DestroyBlocksHUD>();
            var strip = (RectTransform)hud.transform.Find("Beam Selection");
            var names = new[] { "RED", "BLUE", "YELLOW", "GREEN", "PURPLE" };
            int count = DestroyBlocksGame.UnlockedColorCount(game.Elapsed);
            bool even = true;
            for (int i = 0; i < names.Length; i++)
            {
                var segment = (RectTransform)strip.Find(names[i]);
                even &= segment.gameObject.activeSelf == (i < count);
                if (i < count)
                {
                    var attack = segment.Find("Attack").GetComponent<TMPro.TMP_Text>();
                    Check(attack.text==game.AttackPower(new[]{0,3,1,2,4}[i]).ToString() && attack.fontSize==42 && attack.color==segment.GetComponent<Image>().color &&
                        attack.rectTransform.anchorMin.y==1 && attack.rectTransform.offsetMin.y>0,
                        names[i]+" attack is triple size above its matching bar");
                    even &= Mathf.Approximately(segment.anchorMin.x, (float)i / count) &&
                            Mathf.Approximately(segment.anchorMax.x, (float)(i + 1) / count);
                }
            }
            Check(even && strip.anchorMin.x == 0 && strip.anchorMax.x == 1 && strip.rect.height < 45,
                "The thin edge-to-edge strip has " + count + " equal segments in unlock order");
        }

        static IEnumerator BombTests(DestroyBlocksGame game, Action<MouseState> setMouse)
        {
            var bombs = game.Bombs;
            var stock = game.GetComponentInChildren<DestroyBlocksHUD>().transform.Find("Bomb Inventory");
            var stockCount = stock.Find("Count").GetComponent<TMPro.TMP_Text>();
            var defender = game.GetComponentInChildren<DestroyBlocksPlayer>();
            var clock = typeof(DestroyBlocksGame).GetProperty(nameof(game.Elapsed));
            Check(bombs.Count == 0 && !bombs.HasCollected && stock.gameObject.activeSelf, "A new round starts with visible empty bomb inventory");

            void MovePickup(DestroyBlocksBombPickup item, Vector3 position)
            {
                item.GetComponent<Rigidbody>().position = position;
                item.transform.position = position;
                Physics.SyncTransforms();
            }
            DestroyBlocksBombPickup Pickup() => game.GetComponentInChildren<DestroyBlocksBombPickup>();
            var wait = Until(() => game.GetComponentsInChildren<DestroyBlocksBlock>().Any(b => b.ColorIndex == 3),
                3, "Opening blue block did not spawn");
            while (wait.MoveNext()) yield return null;
            clock.SetValue(game, 16f);
            wait = Until(() => Pickup() != null, 3, "The giant did not drop a bomb");
            while (wait.MoveNext()) yield return null;
            var pickup = Pickup();
            var sphere = pickup.GetComponent<SphereCollider>();
            Check(sphere.isTrigger && Mathf.Abs(sphere.bounds.size.x - 1.22f) < .02f &&
                pickup.transform.position.z >= 39, "The giant drops a pass-through bomb the size of a tier-one block");
            MovePickup(pickup, defender.transform.position + Vector3.up * .65f);
            wait = Until(() => bombs.Count == 1 && stock.gameObject.activeSelf, 3, "Contact did not award a bomb and reveal its counter");
            while (wait.MoveNext()) yield return null;
            wait = Frames(2); while (wait.MoveNext()) yield return null;

            clock.SetValue(game, 41f);
            wait = Until(() => Pickup() != null, 3, "A second gold pickup did not appear");
            while (wait.MoveNext()) yield return null;
            pickup = Pickup();
            var blocks = game.GetComponentsInChildren<DestroyBlocksBlock>();
            var reroll = typeof(DestroyBlocksBlock).GetField("nextColorChange", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var openingDeadline = (float)reroll.GetValue(blocks[0]);
            Check(openingDeadline > game.Elapsed && openingDeadline <= game.Elapsed + 3.01f &&
                blocks.All(b => game.IsColorUnlocked(b.ColorIndex)), "Hard rolls from unlocked colors and schedules each next roll within three seconds");
            var first = blocks[0];
            var second = blocks[1];
            var privateFields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var incoming = typeof(DestroyBlocksBlock).GetField("nextColor", privateFields);
            var tickColor = typeof(DestroyBlocksBlock).GetMethod("TickColor", privateFields);
            // Exercise a distinct incoming color so both beam paths are checked deterministically.
            int outgoing = first.ColorIndex;
            int targetColor = outgoing == 0 ? 3 : 0;
            incoming.SetValue(first, targetColor);
            reroll.SetValue(first, game.Elapsed + .5f);
            tickColor.Invoke(first, new object[]{game.Elapsed, 4});
            var rimProperties = new MaterialPropertyBlock();
            first.GetComponent<MeshRenderer>().GetPropertyBlock(rimProperties);
            first.ApplyBeam((outgoing == 1 || targetColor == 1) ? 4 : 1, 20);
            int previewValue = first.Remaining;
            first.ApplyBeam(outgoing, 1);
            first.ApplyBeam(targetColor, 2);
            Check(first.Remaining == previewValue - 3 && Mathf.Approximately(rimProperties.GetFloat("_RimTransition"), .5f),
                "Hard rolling block blends its rim and accepts both beams midway through the preview");
            tickColor.Invoke(first, new object[]{game.Elapsed + 1f, 4});
            first.ApplyBeam(outgoing, 1);
            Check(first.ColorIndex == targetColor && first.Remaining == previewValue - 2,
                "Rolling block commits its preview color and rejects the old beam at the deadline");
            // Fix the two targets' colors for this beam penetration and bomb reward fixture.
            typeof(DestroyBlocksBlock).GetProperty("ColorIndex").SetValue(first, 0);
            typeof(DestroyBlocksBlock).GetProperty("ColorIndex").SetValue(second, 3);
            reroll.SetValue(first,float.PositiveInfinity);reroll.SetValue(second,float.PositiveInfinity);
            incoming.SetValue(second,-1);
            var outside = blocks.First(b => b != first && b != second);
            int row = 0;
            foreach (var block in blocks.Where(b => b != first)) PlaceBlock(block, row++ % 2 == 0 ? 6 : -6, 28 + row * 2);
            PlaceBlock(first, defender.transform.position.x, 15);
            int redReward = DestroyBlocksBlock.RewardForTier(first.Tier);
            first.ApplyBeam(3, 500);
            int initial = first.Remaining;
            MovePickup(pickup, defender.transform.position + new Vector3(0, .65f, 8));
            var fire = game.GetComponentInChildren<DestroyBlocksFire>();
            Check(fire != null,"A flame is available for the beam penetration test");
            typeof(DestroyBlocksFire).GetProperty("ColorIndex").SetValue(fire,0);
            MoveFire(fire, defender.transform.position.x, 10);
            setMouse(new MouseState { buttons = 3 });
            wait = Until(() => bombs.IsAiming && first.Remaining < initial, 3, "Could not fire through a pickup while aiming a bomb");
            while (wait.MoveNext()) yield return null;
            Check(fire.transform.localScale.x < 1f && first.Remaining < initial,"One red beam shrinks the intervening flame and damages the red block");
            Check(bombs.Count == 1 && pickup != null && first.GetComponent<Collider>().enabled,
                "Left and right mouse work together and the beam passes through the pickup");
            Capture("Logs/DestroyBlocksBombAim.png", Camera.main, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None));
            setMouse(new MouseState { buttons = 2, delta = new Vector2(0, 14) });
            Vector3 beforeAim = bombs.Target;
            wait = Until(() => Mathf.Abs(bombs.Target.z - beforeAim.z) > .1f, 2, "Mouse motion did not move the ground reticle");
            while (wait.MoveNext()) yield return null;
            setMouse(new MouseState { buttons = 2 });
            MovePickup(pickup, defender.transform.position + Vector3.up * .65f);
            wait = Until(() => bombs.Count == 2, 3, "Collecting two bombs did not stack");
            while (wait.MoveNext()) yield return null;
            Check(stockCount.text == "2", "The right-hand inventory displays both collected bombs");

            Vector3 target = bombs.Target;
            PlaceBlock(first, target.x - 1.5f, target.z);
            PlaceBlock(second, target.x + 1.5f, target.z);
            PlaceBlock(outside, 6, 36);
            int score = game.DestroyedBlocks, red = game.AttackPower(0), blue = game.AttackPower(3);
            int blueReward = DestroyBlocksBlock.RewardForTier(second.Tier);
            int bossValue = game.Boss.Remaining;
            setMouse(default);
            wait = Until(() => bombs.Count == 1 && !bombs.IsAiming, 3, "Releasing right mouse did not spend exactly one bomb");
            while (wait.MoveNext()) yield return null;
            float nearLaunch=Time.time;
            Vector3 from=defender.transform.position;
            float bossFront=game.Boss.GetComponent<BoxCollider>().bounds.min.z;
            float expectedFlight=.5f*Vector2.Distance(new Vector2(from.x,from.z),new Vector2(target.x,target.z))/(bossFront-from.z);
            Check(game.DestroyedBlocks==score && bombs.transform.Find("Bomb landing area")!=null,"Bomb shows its impact area during flight");
            wait=Until(()=>game.DestroyedBlocks>=score+2,2,"Bomb did not detonate on landing");
            while(wait.MoveNext()) yield return null;
            float nearFlight=Time.time-nearLaunch;
            Check(Mathf.Abs(nearFlight-expectedFlight)<.025f+Time.deltaTime && nearFlight<.45f,$"Near throw lands in {nearFlight:F3}s (expected {expectedFlight:F3}s)");
            Check(bombs.transform.Find("Bomb shockwave")!=null,"Blast area remains visible at impact");
            Check(game.DestroyedBlocks == score + 2 && game.AttackPower(0) == red + redReward &&
                game.AttackPower(3) == blue + blueReward && outside != null && outside.GetComponent<Collider>().enabled,
                "The blast instantly shatters nearby red and blue blocks at full value, awards each color and spares distant blocks");

            setMouse(new MouseState { buttons = 2 });
            wait = Until(() => bombs.IsAiming, 2, "Could not aim the second bomb");
            while (wait.MoveNext()) yield return null;
            setMouse(new MouseState { buttons = 2, delta = new Vector2(0, Screen.height * 2) });
            var bossBounds = game.Boss.GetComponent<BoxCollider>().bounds;
            wait = Until(() => bombs.Target.z + DestroyBlocksBombs.BlastRadius >= bossBounds.min.z, 3, "Could not aim at the giant block");
            while (wait.MoveNext()) yield return null;
            setMouse(default);
            wait = Until(() => bombs.Count == 0 && !bombs.IsAiming, 2, "Second release did not spend the last bomb");
            while (wait.MoveNext()) yield return null;
            float farLaunch=Time.time;
            Check(Mathf.Abs(bombs.Target.z-bossFront)<.001f,"Farthest aim stops at the boss front face");
            wait=Until(()=>bombs.transform.Find("Bomb landing area")==null,2,"Far throw failed to land");
            while(wait.MoveNext()) yield return null;
            Check(Mathf.Abs(Time.time-farLaunch-.5f)<.025f+Time.deltaTime,$"Far throw lands in {Time.time-farLaunch:F3}s");
            Check(game.Boss.Remaining == bossValue && game.IsRunning && bombs.HasCollected && stock.gameObject.activeSelf && stockCount.text == "0",
                "A bomb aimed at the giant leaves it intact and the empty inventory remains visible");
            setMouse(new MouseState { buttons = 2 });
            wait = Frames(3); while (wait.MoveNext()) yield return null;
            Check(!bombs.IsAiming && bombs.Count == 0, "An empty inventory cannot arm another bomb");
            setMouse(default);
        }

        static void VerifyOpeningBossTransition(DestroyBlocksBoss boss)
        {
            var mesh = boss.GetComponent<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            int tint = Shader.PropertyToID("_BaseColor");
            Vector4 ReadTint()
            {
                mesh.GetPropertyBlock(properties);
                return properties.HasProperty(tint) ? properties.GetColor(tint) : mesh.sharedMaterial.GetColor(tint);
            }

            float end = DestroyBlocksBoss.ColorInterval;
            Check(DestroyBlocksBoss.TransitionDuration == 1f, "The boss color change lasts one second");
            float start = end - DestroyBlocksBoss.TransitionDuration;
            boss.Tick(start - .01f);
            int outgoing = boss.ColorIndex;
            Vector4 initialTint = ReadTint();
            Check(boss.NextColorIndex == -1, "The boss has a single color until one second before the change");

            boss.Tick(start);
            int incoming = boss.NextColorIndex;
            Check(boss.ColorIndex == outgoing && incoming == (outgoing == 0 ? 3 : 0),
                "The first transition chooses the other unlocked starting color at the one-second boundary");
            int before = boss.Remaining;
            boss.ApplyBeam(incoming, 7);
            Check(boss.Remaining == before - 7, "The incoming beam deals damage from the first instant of the transition");

            boss.Tick(start + .25f);
            Vector4 earlyTint = ReadTint();
            boss.Tick(end - .25f);
            Vector4 lateTint = ReadTint();
            boss.Tick(end - .001f);
            before = boss.Remaining;
            boss.ApplyBeam(outgoing, 13);
            Check(boss.Remaining == before - 13 && boss.ColorIndex == outgoing && boss.NextColorIndex == incoming,
                "The outgoing beam still deals damage immediately before the transition ends");

            boss.Tick(end);
            Vector4 finalTint = ReadTint();
            Check(Vector4.Distance(initialTint, earlyTint) > .01f &&
                Vector4.Distance(earlyTint, finalTint) > Vector4.Distance(lateTint, finalTint) + .01f &&
                Vector4.Distance(lateTint, finalTint) > .01f, "The boss neon gradually moves from the old to the new tint");
            Check(boss.ColorIndex == incoming && boss.NextColorIndex == -1, "The announced color becomes the sole boss color exactly on time");
            before = boss.Remaining;
            boss.ApplyBeam(outgoing, 5);
            Check(boss.Remaining == before + 5, "The outgoing beam increases the boss number once the transition ends");
            boss.ApplyBeam(incoming, 8);
            Check(boss.Remaining == before - 3, "The new beam continues damaging the boss after the transition");
        }

        static IEnumerator BossVictoryTest(DestroyBlocksGame mode, Action<int, bool> fireBeam)
        {
            var boss = mode.Boss;
            var spawner = mode.GetComponent<DestroyBlocksSpawner>();
            var wait = Until(() => spawner.GetComponentsInChildren<DestroyBlocksBlock>().Length > 0, 3, "Opening wave was empty");
            while (wait.MoveNext()) yield return null;
            void OpenFiringLane()
            {
                var blocks = spawner.GetComponentsInChildren<DestroyBlocksBlock>();
                for (int i = 0; i < blocks.Length; i++)
                    PlaceBlock(blocks[i], i % 2 == 0 ? 6 : -6, 22 + 4 * (i / 2));
            }
            OpenFiringLane();

            int matching = boss.ColorIndex;
            int wrong = matching == 0 ? 3 : 0;
            int start = boss.Remaining;
            int PopupCount() => Object.FindObjectsByType<TileEffectPopup>(FindObjectsSortMode.None).Length;
            int initialPopups = PopupCount();
            fireBeam(wrong, true);
            wait = Until(() => boss.Remaining > start, 2, "The exposed boss did not gain value from the wrong beam");
            while (wait.MoveNext()) yield return null;
            int firstHit = boss.Remaining;
            float beamStarted = Time.fixedTime;
            wait = PhysicsSeconds(.36f); while (wait.MoveNext()) yield return null;
            Check(Mathf.Abs((boss.Remaining - firstHit) * .05f - (Time.fixedTime - beamStarted)) <= .07f,
                "The held beam applies its attack power twenty times per second");
            var flame = boss.GetComponent<DestroyBlocksBlockFlame>();
            Check(boss.IsOvercharged && flame != null && flame.enabled && PopupCount() == initialPopups,
                "The wrong beam increases the boss number, ignites its warning flame and shows no extra caption");
            Capture("Logs/DestroyBlocksBossWrongHit.png", Camera.main, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None));
            var beamSound = mode.GetComponentInChildren<DestroyBlocksPlayer>().GetComponentInChildren<AudioSource>();
            Check(beamSound.loop && beamSound.clip.name=="BeamLoop" && Mathf.Approximately(beamSound.pitch,1.5f) && beamSound.isPlaying,"Original beam loop plays at 1.5x pitch while the laser is active");
            fireBeam(matching, false);
            var beam = mode.GetComponentInChildren<DestroyBlocksPlayer>().GetComponentInChildren<LineRenderer>();
            wait = Until(() => !beam.enabled, 2, "Releasing the mouse did not stop the boss beam");
            while (wait.MoveNext()) yield return null;
            Check(!beamSound.isPlaying,"Releasing the laser stops the beam loop");
            wait = Seconds(DestroyBlocksEffects.MismatchDuration + .04f);
            while (wait.MoveNext()) yield return null;
            int beforeMatch = boss.Remaining;
            Check(!boss.IsOvercharged && !flame.enabled, "The giant block's warning expires after the beam is released");
            fireBeam(matching, true);
            wait = Until(() => boss.Remaining < beforeMatch, 2, "The matching beam did not damage the exposed boss");
            while (wait.MoveNext()) yield return null;
            fireBeam(matching, false);
            wait = Frames(3); while (wait.MoveNext()) yield return null;
            beforeMatch = boss.Remaining;
            boss.ApplyBeam(matching, 37);
            Check(boss.Remaining == beforeMatch - 37 && PopupCount() == initialPopups,
                "A matching boss hit subtracts its full attack power without an extra caption");
            var clock = typeof(DestroyBlocksGame).GetProperty(nameof(mode.Elapsed));
            VerifyOpeningBossTransition(boss);
            for (int turn = 2; turn <= 4; turn++)
            {
                int previous = boss.ColorIndex;
                float change = turn * DestroyBlocksBoss.ColorInterval;
                clock.SetValue(mode, change - DestroyBlocksBoss.TransitionDuration + .01f);
                wait = Until(() => boss.NextColorIndex >= 0, 2, "The boss did not start its next color transition");
                while (wait.MoveNext()) yield return null;
                int incoming = boss.NextColorIndex;
                Check(incoming != previous && mode.IsColorUnlocked(incoming), "Boss transition " + turn + " selects a different unlocked color");
                if (turn == 2)
                {
                    int other = Enumerable.Range(0, 5).First(color => mode.IsColorUnlocked(color) && color != previous && color != incoming);
                    int remaining = boss.Remaining;
                    boss.ApplyBeam(other, 9);
                    Check(boss.Remaining == remaining + 9 && boss.IsOvercharged,
                        "A third unlocked beam still increases the number and triggers the warning during a transition");
                }
                clock.SetValue(mode, change + .01f);
                wait = Until(() => boss.ColorIndex != previous, 2, "Boss repeated its color or missed its scheduled change");
                while (wait.MoveNext()) yield return null;
                Check(boss.ColorIndex == incoming && boss.NextColorIndex == -1, "Boss color change " + turn + " commits the announced color");
            }

            foreach (var block in spawner.GetComponentsInChildren<DestroyBlocksBlock>())
                block.ApplyBeam(block.ColorIndex, block.Remaining);
            clock.SetValue(mode, 3600f);
            wait = Until(() => spawner.GetComponentsInChildren<DestroyBlocksBlock>().Count(b => b.GetComponent<Collider>().enabled) >= 2,
                4, "Rolling blocks stopped arriving in the one-hour wave");
            while (wait.MoveNext()) yield return null;
            Check(mode.IsRunning && !mode.Cleared && boss.Remaining > 0, "Clearing normal blocks or surviving for an hour does not finish the game");
            OpenFiringLane();

            matching = boss.ColorIndex;
            int finishCount = 0;
            mode.GameEnded += _ => finishCount++;
            boss.ApplyBeam(matching, boss.Remaining - 1);
            Check(mode.IsRunning && boss.Remaining == 1, "The round keeps running with one boss point left");
            fireBeam(matching, true);
            wait = Until(() => !mode.IsRunning, 3, "The final matching beam did not finish the game");
            while (wait.MoveNext()) yield return null;
            fireBeam(matching, false);
            float elapsed = mode.Elapsed;
            mode.HitFire();
            wait = Until(() => ActiveButton("Restart") != null, 5, "Victory did not present the result menu");
            while (wait.MoveNext()) yield return null;
            Check(mode.Cleared && finishCount == 1 && !spawner.IsActive && mode.Elapsed == elapsed &&
                Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.text == "GAME CLEAR"),
                "Destroying the giant block freezes the waves and timer and shows a single GAME CLEAR result");
            Capture("Logs/DestroyBlocksClear.png", Camera.main, Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None));
        }

        static void MoveFire(DestroyBlocksFire fire, float x, float z)
        {
            var body = fire.GetComponent<Rigidbody>();
            var pos = new Vector3(x, body.position.y, z);
            body.position = pos;
            fire.transform.position = pos;
            Physics.SyncTransforms();
        }
        static IEnumerator HardMotion()
        {
            float normalSide = 0, normalForward = 0;
            foreach(var level in new[]{DestroyBlocksDifficulty.Normal,DestroyBlocksDifficulty.Hard})
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("DestroyBlocks");
                var wait=Until(()=>ActiveButton("Start")!=null,20,"Missing difficulty chooser");
                while(wait.MoveNext())yield return null;
                ActiveButton(level.ToString()).onClick.Invoke();
                ActiveButton("Start").onClick.Invoke();
                var mode=Object.FindFirstObjectByType<DestroyBlocksGame>();
                wait=Until(()=>mode.IsRunning,12,"Round did not start");
                while(wait.MoveNext())yield return null;
                var source=mode.GetComponent<DestroyBlocksSpawner>();
                source.Initialize(8,41,0,null,null,level);
                foreach(var cube in source.GetComponentsInChildren<DestroyBlocksBlock>()) if(!cube.GetComponent<BoxCollider>().enabled) cube.gameObject.SetActive(false);
                UnityEngine.Random.InitState(743);
                source.Tick(0);
                var block=source.GetComponentsInChildren<DestroyBlocksBlock>().Single(b=>b.Bounces);
                var fields=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                float side=Mathf.Abs((float)typeof(DestroyBlocksBlock).GetField("lateralSpeed",fields).GetValue(block));
                float forward=(float)typeof(DestroyBlocksBlock).GetProperty("Speed",fields).GetValue(block);
                if(level==DestroyBlocksDifficulty.Normal){normalSide=side;normalForward=forward;}
                else Check(Mathf.Approximately(side,normalSide*1.4f) && Mathf.Approximately(forward,normalForward),"Hard multiplies only bounce speed by 1.4");
                var effects=mode.GetComponent<DestroyBlocksEffects>();
                typeof(DestroyBlocksEffects).GetField("nextFire",fields).SetValue(effects,0f);
                effects.SendMessage("Update");
                Physics.SyncTransforms();
                var fire=mode.GetComponentInChildren<DestroyBlocksFire>();
                var bounds=fire.GetComponent<Collider>().bounds.size;
                float width=level==DestroyBlocksDifficulty.Hard?2f:1f;
                Check(Mathf.Abs(bounds.x-1.32f*width)<.001f && Mathf.Abs(bounds.y-1.8f)<.001f &&
                    Mathf.Abs(bounds.z-1.32f)<.001f && Mathf.Abs(fire.transform.Find("Outer flames").localScale.x-1.8f*width)<.001f,
                    level+" fire mesh and contact dimensions");
                mode.gameObject.SetActive(false);
            }
        }

        static IEnumerator Tests()
        {
            var wait=Frames(8);while(wait.MoveNext())yield return null;
            GamePlayButton("DestroyBlocks").onClick.Invoke();
            wait=DestroyBlocksTests();while(wait.MoveNext())yield return null;
            GamePlayButton("DestroyBlocks").onClick.Invoke();
            wait=Until(()=>ActiveButton("Start")!=null,10,"Missing DestroyBlocks start");
            while(wait.MoveNext())yield return null;
            ActiveButton("Hard").onClick.Invoke();
            ActiveButton("Start").onClick.Invoke();
            var mode=Object.FindFirstObjectByType<DestroyBlocksGame>();
            wait=Until(()=>mode.IsRunning && mode.GetComponentInChildren<DestroyBlocksBlock>()!=null,10,"Missing live block");
            while(wait.MoveNext())yield return null;
            var cube=mode.GetComponentInChildren<DestroyBlocksBlock>();
            float initialSide=cube.transform.localScale.x;
            cube.ApplyBeam((cube.ColorIndex+1)%5,100-cube.Remaining);
            Check(cube.transform.localScale.x==initialSide,"Growth starts at the existing size");
            wait=PhysicsSeconds(.5f);while(wait.MoveNext())yield return null;
            Check(cube.transform.localScale.x>initialSide && cube.transform.localScale.x<1.92f,"Growth is intermediate halfway through");
            wait=PhysicsSeconds(.54f);while(wait.MoveNext())yield return null;
            Check(Mathf.Abs(cube.transform.localScale.x-1.92f)<.001f,"100 reaches tier-three size");
            cube.ApplyBeam(cube.ColorIndex,90);
            wait=PhysicsSeconds(.5f);while(wait.MoveNext())yield return null;
            Check(cube.transform.localScale.x<1.92f && cube.transform.localScale.x>1.57f,"100 to 10 shrinks continuously");
            wait=PhysicsSeconds(.54f);while(wait.MoveNext())yield return null;
            Check(Mathf.Abs(cube.transform.localScale.x-1.57f)<.001f,"Shrink finishes at tier two after one second");
            string[] names={"RED","YELLOW","GREEN","BLUE","PURPLE"};
            var attackNumber=(RectTransform)mode.GetComponentInChildren<DestroyBlocksHUD>().transform.Find("Beam Selection/"+names[cube.ColorIndex]+"/Attack");
            cube.ApplyBeam(cube.ColorIndex,10);
            var reward=mode.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Single(t=>t.name.StartsWith("Reward +"));
            wait=Seconds(.5f);while(wait.MoveNext())yield return null;
            Check(reward.isActiveAndEnabled && !reward.canvasRenderer.cull && reward.textInfo.characterCount>0,"Reward is visible midway through its HUD flight");
            wait=Until(()=>reward!=null && Vector3.Distance(attackNumber.TransformPoint(attackNumber.rect.center),reward.transform.position)<1f,1,"Reward did not reach its matching attack number");
            while(wait.MoveNext())yield return null;
            Check(true,"Reward reaches the center of the matching attack number while still visible");

            var effects=mode.GetComponent<DestroyBlocksEffects>();
            var nextFire=typeof(DestroyBlocksEffects).GetField("nextFire",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            foreach(int elapsed in new[]{0,9,10,29,30,59,60})
            {
                typeof(DestroyBlocksGame).GetProperty("Elapsed").SetValue(mode,(float)elapsed);
                foreach(var old in mode.GetComponentsInChildren<DestroyBlocksFire>()) Object.DestroyImmediate(old.gameObject);
                var colors=new HashSet<int>();
                for(int i=0;i<100;i++)
                {
                    nextFire.SetValue(effects,0f);
                    effects.SendMessage("Update");
                    var flame=mode.GetComponentInChildren<DestroyBlocksFire>();
                    colors.Add(flame.ColorIndex);
                    Object.DestroyImmediate(flame.gameObject);
                }
                Check(colors.SetEquals(Enumerable.Range(0,5).Where(c=>DestroyBlocksGame.IsColorUnlocked(c,elapsed))),"Spawned fire palette matches unlocked beams at "+elapsed+" seconds");
            }
            foreach(var level in new[]{DestroyBlocksDifficulty.Easy,DestroyBlocksDifficulty.Normal})
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("DestroyBlocks");
                wait=Until(()=>ActiveButton("Start")!=null,12,"Difficulty selection did not reopen");
                while(wait.MoveNext())yield return null;
                Check(!ActiveButton("Start").interactable,"Fresh briefing has no selected difficulty");
                ActiveButton(level.ToString()).onClick.Invoke();
                ActiveButton("Start").onClick.Invoke();
                mode=Object.FindFirstObjectByType<DestroyBlocksGame>();
                wait=Until(()=>mode.IsRunning && mode.GetComponentInChildren<DestroyBlocksBlock>()!=null,12,"Selected difficulty did not start");
                while(wait.MoveNext())yield return null;
                cube=mode.GetComponentInChildren<DestroyBlocksBlock>();
                bool easy=level==DestroyBlocksDifficulty.Easy;
                Check(DestroyBlocksGame.UnlockedColorCount(29.99f,level)==2 &&
                    DestroyBlocksGame.UnlockedColorCount(30f,level)==3 &&
                    DestroyBlocksGame.UnlockedColorCount(59.99f,level)==3 &&
                    DestroyBlocksGame.UnlockedColorCount(60f,level)==(easy?3:4),"Difficulty unlock boundaries: "+level);
                int cubeBefore=cube.Remaining, giant=mode.Boss.Remaining;
                cube.ApplyBeam((cube.ColorIndex+1)%5,3);
                mode.Boss.ApplyBeam((mode.Boss.ColorIndex+1)%5,3);
                Check(cube.Remaining==cubeBefore+(easy?0:2) && mode.Boss.Remaining==giant+(easy?0:2),"Odd mismatch power on ordinary and giant cubes: "+level);
                cube.ApplyBeam((cube.ColorIndex+1)%5,4);
                mode.Boss.ApplyBeam((mode.Boss.ColorIndex+1)%5,4);
                Check(cube.Remaining==cubeBefore+(easy?0:4) && mode.Boss.Remaining==giant+(easy?0:4),"Even mismatch power on ordinary and giant cubes: "+level);
                typeof(DestroyBlocksGame).GetProperty("Elapsed").SetValue(mode,70f);
                wait=Frames(3);while(wait.MoveNext())yield return null;
                Check(mode.Difficulty==level && Enumerable.Range(0,5).Count(c=>mode.IsColorUnlocked(c))==(easy?3:4) &&
                    !mode.IsColorUnlocked(4) && mode.IsColorUnlocked(2)==!easy,"Late beam palette: "+level);
                effects=mode.GetComponent<DestroyBlocksEffects>();
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                nextFire.SetValue(effects,0f);
                effects.SendMessage("Update");
                float delay=(float)nextFire.GetValue(effects)-mode.Elapsed;
                Check(easy ? mode.GetComponentInChildren<DestroyBlocksFire>()==null : delay>=8 && delay<=16,
                    "Fire spawn rule: "+level);
                var dropTimer=typeof(DestroyBlocksBombs).GetField("nextDrop",flags);
                dropTimer.SetValue(mode.Bombs,0f);
                mode.Bombs.SendMessage("Update");
                delay=(float)dropTimer.GetValue(mode.Bombs)-mode.Elapsed;
                float frequency=easy?1f:1.3f;
                Check(delay>=12f/frequency-.001f && delay<=20f/frequency+.001f,"Bomb interval: "+level);
                mode.HitFire();
                wait=Until(()=>ActiveButton("Restart")!=null,3,"Missing restart");
                while(wait.MoveNext())yield return null;
                ActiveButton("Restart").onClick.Invoke();
                wait=Until(()=>mode==null && Object.FindFirstObjectByType<DestroyBlocksGame>()?.IsRunning==true,10,"Difficulty restart failed");
                while(wait.MoveNext())yield return null;
                Check(Object.FindFirstObjectByType<DestroyBlocksGame>().Difficulty==level,"Restart preserves "+level);
            }


        }
        static void Capture(string path, Camera camera, params Canvas[] canvases)
        {
            var roots = canvases.Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                .Select(c => new { canvas = c, c.worldCamera, c.planeDistance }).ToArray();
            var rt = new RenderTexture(1600, 900, 24);
            var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            foreach (var root in roots)
            {
                root.canvas.renderMode = RenderMode.ScreenSpaceCamera;
                root.canvas.worldCamera = camera;
                root.canvas.planeDistance = camera.nearClipPlane + .1f;
            }
            camera.targetTexture = rt;
            Canvas.ForceUpdateCanvases(); camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            camera.targetTexture = null; RenderTexture.active = previous;
            foreach (var root in roots)
            {
                root.canvas.worldCamera = root.worldCamera;
                root.canvas.planeDistance = root.planeDistance;
                root.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            Object.DestroyImmediate(texture); Object.DestroyImmediate(rt);
        }
    }
}



