using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeonArcade
{
    [RequireComponent(typeof(DestroyBlocksGame))]
    [DefaultExecutionOrder(-150)]
    public sealed class DestroyBlocksMenu : MonoBehaviour
    {
        DestroyBlocksGame game;
        GameObject briefing, results, exitPrompt;
        TMP_Text countdown, resultTitle, details;
        TMP_Text pausedLevel;
        ResultButtons resultButtons;
        float startTime;
        float pauseTime, previousTimeScale;
        bool promptOpen;
        bool countingDown;
        static DestroyBlocksDifficulty? restartDifficulty;
        DestroyBlocksDifficulty? selectedDifficulty;
        readonly Button[] levels = new Button[3];
        internal static readonly Color[] levelColors = { new Color(1,.78f,.09f),new Color(.34f,.78f,1),new Color(.35f,.09f,.56f) };
        Button startButton;
        CanvasGroup startAppearance;
        readonly CanvasGroup[] levelAppearance = new CanvasGroup[3];

        void SetLevelAppearance(int index, bool selected)
        {
            StyleLevel(levels[index],levelAppearance[index],selected);
        }
        internal static void StyleLevel(Button button,CanvasGroup appearance,bool selected)
        {
            var colors = button.colors;
            Color resting = selected ? Color.white : new Color(.63f, .63f, .63f);
            colors.normalColor = colors.selectedColor = resting;
            colors.highlightedColor = selected ? Color.white : new Color(.86f, .86f, .86f);
            colors.pressedColor = Color.white;
            button.colors = colors;
            appearance.alpha = selected ? 1f : .55f;
        }

        void Awake()
        {
            game = GetComponent<DestroyBlocksGame>();
            game.GameEnded += ShowResult;

            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
            events.GetComponent<EventSystem>().sendNavigationEvents = false;
            var canvas = new GameObject("DestroyBlocks Menu", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 10;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;

            var font = TMP_Settings.defaultFontAsset;
            var intro = ArcadeMenu.Backdrop("DestroyBlocks Briefing", canvas.transform, .67f);
            briefing = intro.gameObject;
            var title = ArcadeMenu.Label(intro, "Title", "DestroyBlocks", font, 68,
                new Vector2(0, 230), new Vector2(760, 95));
            title.fontStyle = FontStyles.Bold;
            startButton = ArcadeMenu.PlayButton(intro, "Play", "Start", font, new Vector2(0, -40), Color.white, Play);
            GameMenuOptions.Button(intro,"Back",font,new Vector2(0,-192),new Vector2(220,72),ArcadeMenu.ButtonBlue,ChangeGame);
            startButton.interactable=false;
            startAppearance = startButton.gameObject.AddComponent<CanvasGroup>();
            startAppearance.alpha = .32f;
            foreach(DestroyBlocksDifficulty level in System.Enum.GetValues(typeof(DestroyBlocksDifficulty)))
            {
                int i=(int)level;
                var choice=GameMenuOptions.Button(intro,level.ToString(),font,new Vector2((i-1)*250,112),new Vector2(220,76),levelColors[i],()=>SelectDifficulty(level));
                levelAppearance[i] = choice.gameObject.AddComponent<CanvasGroup>();
                choice.GetComponentInChildren<TMP_Text>().color = level==DestroyBlocksDifficulty.Hard ? new Color(1,.18f,.20f) : new Color(.035f,.06f,.10f);
                levels[i]=choice;
                SetLevelAppearance(i, false);
            }
            startButton.GetComponentInChildren<TMP_Text>().color = new Color(.06f,.08f,.12f);
            countdown = ArcadeMenu.Label(canvas.transform, "Start Countdown", "", font, 180, Vector2.zero, new Vector2(500, 300));
            countdown.color = Color.red;
            countdown.gameObject.SetActive(false);

            var overlay = ArcadeMenu.Backdrop("Result Overlay", canvas.transform, .82f);
            results = overlay.gameObject;
            var card = ArcadeMenu.Rect("Result Card", overlay);
            card.sizeDelta = new Vector2(680, 480);
            card.gameObject.AddComponent<Image>().color = new Color(.035f, .06f, .105f, .98f);
            resultTitle = ArcadeMenu.Label(card, "Result Title", "GAME OVER", font, 48,
                new Vector2(0, 148), new Vector2(600, 76));
            resultTitle.color = new Color(1, .36f, .42f);
            details = ArcadeMenu.Label(card, "Result Details", "", font, 30,
                new Vector2(0, 18), new Vector2(600, 155));
            ArcadeMenu.Label(card, "Menu Keys", "LEFT / RIGHT: SELECT     ENTER: CONFIRM", font, 17,
                new Vector2(0, -103), new Vector2(600, 34));
            resultButtons = new ResultButtons(card, font, Restart, ChangeGame, replay: Replay);
            results.SetActive(false);

            var prompt = ArcadeMenu.Backdrop("Quit Confirmation", canvas.transform, .86f);
            exitPrompt = prompt.gameObject;
            var dialog = ArcadeMenu.Rect("Dialog", prompt);
            dialog.sizeDelta = new Vector2(820, 430);
            dialog.gameObject.AddComponent<Image>().color = new Color(.034f, .065f, .12f, 1);
            ArcadeMenu.Label(dialog, "Question", "Game paused", font,
                34, new Vector2(0, 147), new Vector2(610, 96));
            ControlSettings.Gear(prompt,font,false,true,game.SetMusicVolume,dialog);
            
            pausedLevel = ArcadeMenu.Label(dialog,"Difficulty","",font,40,new Vector2(0,47),new Vector2(500,65));
            ConfirmationButton("RePlay", 0, new Color(.42f,.17f,.56f), Replay);
            ConfirmationButton("Exit", 230, new Color(.65f,.09f,.13f), ChangeGame);
            ConfirmationButton("Resume", -230, ArcadeMenu.ButtonBlue, Resume);
            exitPrompt.SetActive(false);

            void ConfirmationButton(string caption,float x,Color color,UnityEngine.Events.UnityAction action)
                => AddPauseButton(dialog,font,caption,x,color,action);
        }
        internal static void AddPauseButton(RectTransform dialog,TMP_FontAsset font,string caption,float x,Color color,UnityEngine.Events.UnityAction action)
        {
                var rect = ArcadeMenu.Rect(caption, dialog);
                rect.sizeDelta = new Vector2(206, 66);
                rect.anchoredPosition = new Vector2(x, -145);
                var background = rect.gameObject.AddComponent<Image>();
                background.color = color;
                var choice = rect.gameObject.AddComponent<Button>();
                choice.targetGraphic = background;
                choice.onClick.AddListener(action);
                ArcadeMenu.Stretch(ArcadeMenu.Label(rect, "Label", caption, font, 30, Vector2.zero, Vector2.zero).rectTransform);
        }

        void Start()
        {
            MainMenu.SetCursor(false);
            if (!restartDifficulty.HasValue) return;
            selectedDifficulty=restartDifficulty;
            restartDifficulty=null;
            StartRound();
        }

        void SelectDifficulty(DestroyBlocksDifficulty level)
        {
            if(selectedDifficulty.HasValue)
            {
                int old=(int)selectedDifficulty.Value;
                SetLevelAppearance(old, false);
                levels[old].image.color=levelColors[old];
                levels[old].transform.localScale=Vector3.one;
            }
            selectedDifficulty=level;
            SetLevelAppearance((int)level, true);
            startAppearance.alpha = 1f;
            startButton.interactable=true;
        }

        public void Play()
        {
            if (!selectedDifficulty.HasValue || !briefing.activeSelf || countingDown) return;
            briefing.SetActive(false);
            startTime = Time.unscaledTime + 3f;
            countingDown = true;
            countdown.text = "3";
            countdown.gameObject.SetActive(true);
            MainMenu.SetCursor(false);
        }

        void Update()
        {
            if (briefing.activeSelf && selectedDifficulty.HasValue)
            {
                int i=(int)selectedDifficulty.Value;
                float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*5f);
                levels[i].image.color=Color.Lerp(levelColors[i],Color.white,.20f+.35f*pulse);
                levels[i].transform.localScale=Vector3.one*(1.025f+.035f*pulse);
            }
            if (ControlSettings.Blocking) return;
            var keys = Keyboard.current;
            if (promptOpen)
            {
                if (keys != null && (keys.escapeKey.wasPressedThisFrame || keys.nKey.wasPressedThisFrame)) Resume();
                else if (keys != null && keys.yKey.wasPressedThisFrame) ChangeGame();
                return;
            }
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                promptOpen = true;
                pauseTime = Time.unscaledTime;
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0;
                game.SetPaused(true);
                MainMenu.SetCursor(false);
                pausedLevel.text = selectedDifficulty?.ToString() ?? "";
                pausedLevel.color = selectedDifficulty == DestroyBlocksDifficulty.Hard ? Color.red :
                    selectedDifficulty == DestroyBlocksDifficulty.Normal ? levelColors[1] : Color.yellow;
                exitPrompt.SetActive(true);
                return;
            }
            if (results.activeSelf) resultButtons.HandleKeyboard();
            if (!countingDown) return;
            float remaining = startTime - Time.unscaledTime;
            if (remaining > 0) countdown.SetText("{0}", Mathf.Ceil(remaining));
            else StartRound();
        }

        void Resume()
        {
            if (!promptOpen) return;
            promptOpen = false;
            exitPrompt.SetActive(false);
            Time.timeScale = previousTimeScale;
            if (countingDown) startTime += Time.unscaledTime - pauseTime;
            MainMenu.SetCursor(false);
            game.SetPaused(false);
        }

        void StartRound()
        {
            countingDown = false;
            briefing.SetActive(false);
            countdown.gameObject.SetActive(false);
            MainMenu.SetCursor(false);
            game.BeginPlay(selectedDifficulty.Value);
        }

        void ShowResult(string summary)
        {
            MainMenu.SetCursor(false);
            details.text = summary;
            if (game.Cleared)
            {
                resultTitle.text = "GAME CLEAR";
                resultTitle.color = new Color(.36f, 1f, .75f);
                StartCoroutine(ShowAfterEffect(.8f));
            }
            else if (game.Burned) StartCoroutine(ShowAfterEffect(DestroyBlocksEffects.BurnDuration));
            else OpenResult();
        }

        System.Collections.IEnumerator ShowAfterEffect(float duration)
        {
            yield return new WaitForSeconds(duration);
            OpenResult();
        }

        void OpenResult()
        {
            results.SetActive(true);
            resultButtons.Select(0);
        }

        public void Restart()
        {
            if (!results.activeSelf) return;
            restartDifficulty = game.Difficulty;
            SceneManager.LoadScene("DestroyBlocks");
        }

        void Replay()
        {
            if (promptOpen) Resume();
            restartDifficulty = null;
            SceneManager.LoadScene("DestroyBlocks");
        }

        public void ChangeGame()
        {
            restartDifficulty = null;
            SceneManager.LoadScene("MainMenu");
        }

        void OnDestroy()
        {
            if (promptOpen) Time.timeScale = previousTimeScale;
            if (game != null) game.GameEnded -= ShowResult;
        }
    }
}
