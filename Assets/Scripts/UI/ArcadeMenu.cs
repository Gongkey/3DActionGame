using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NeonArcade
{
    internal static class ArcadeMenu
    {
        public static readonly Color Cyan = new Color(.4f, .95f, 1f);
        public static readonly Color ButtonBlue = new Color(.04f, .48f, .85f, .95f);
        public static readonly Vector2 PlaySize = new Vector2(480, 140);

        public static RectTransform Rect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static RectTransform Backdrop(string name, Transform parent, float opacity)
        {
            var rect = Rect(name, parent);
            Stretch(rect);
            rect.gameObject.AddComponent<Image>().color = new Color(.014f, .025f, .06f, opacity);
            return rect;
        }

        public static TMP_Text Label(Transform parent, string name, string caption, TMP_FontAsset font,
                                     float fontSize, Vector2 position, Vector2 size)
        {
            var rect = Rect(name, parent);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.font = font;
            label.fontSize = fontSize;
            label.text = caption;
            label.alignment = TextAlignmentOptions.Center;
            return label;
        }

        internal static TMP_Text PauseHint(RectTransform parent,TMP_FontAsset font,float top)
        {
            var label=Label(parent,"Pause hint","Esc to Stop",font,20,Vector2.zero,new Vector2(180,32));
            var rect=label.rectTransform;
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.up;
            rect.anchoredPosition=new Vector2(22,-top);
            label.alignment=TextAlignmentOptions.MidlineLeft;
            label.enabled=false;
            return label;
        }

        public static Material Neon(TMP_Text text, Color color)
        {
            var material = new Material(text.fontSharedMaterial);
            material.EnableKeyword("UNDERLAY_ON");
            material.SetColor("_UnderlayColor", color);
            material.SetFloat("_UnderlayDilate", .35f);
            material.SetFloat("_UnderlaySoftness", .6f);
            text.fontSharedMaterial = material;
            text.color = color;
            return material;
        }

        public static Button PlayButton(Transform parent, string name, string caption, TMP_FontAsset font,
                                        Vector2 position, Color fill, UnityAction onClick)
        {
            var rect = Rect(name, parent);
            rect.sizeDelta = PlaySize;
            rect.anchoredPosition = position;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = fill;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            var label = Label(rect, "Label", caption, font, 64, Vector2.zero, PlaySize - new Vector2(28, 12));
            label.enableAutoSizing = true;
            label.fontSizeMin = 32;
            label.fontSizeMax = 64;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            for (int i = 5; i >= 0; i--)
            {
                var glow = Rect("Glow " + i, rect);
                glow.SetAsFirstSibling();
                Stretch(glow);
                float spread = 3 + i * 4;
                glow.offsetMin = Vector2.one * -spread;
                glow.offsetMax = Vector2.one * spread;
                var rim = glow.gameObject.AddComponent<Image>();
                rim.raycastTarget = false;
                rim.color = new Color(fill.r, fill.g, fill.b, i == 0 ? .28f : .035f);
            }
            return button;
        }
    }

    internal sealed class ResultButtons
    {
        readonly Button[] buttons;
        readonly Color[] selectedColors = { new Color(.1f, .65f, 1f), new Color(.85f, .18f, .23f), new Color(.48f, .25f, .82f) };
        public int Selected { get; private set; }

        public ResultButtons(Transform card, TMP_FontAsset font, UnityAction restart, UnityAction exit,
                             UnityAction replay = null, Button restartButton = null, Button exitButton = null)
        {
            buttons = new Button[replay == null ? 2 : 3];
            buttons[0] = Configure(0, restartButton, "Restart", restart);
            if (replay != null) buttons[1] = Configure(1, null, "RePlay", replay);
            int last = buttons.Length - 1;
            buttons[last] = Configure(last, exitButton, "Exit", exit);

            Button Configure(int index, Button button, string caption, UnityAction action)
            {
                if (button == null)
                {
                    var rect = ArcadeMenu.Rect(caption, card);
                    var image = rect.gameObject.AddComponent<Image>();
                    button = rect.gameObject.AddComponent<Button>();
                    button.targetGraphic = image;
                    ArcadeMenu.Stretch(ArcadeMenu.Label(rect, "Label", caption, font, 24, Vector2.zero, Vector2.zero).rectTransform);
                }
                button.GetComponentInChildren<TMP_Text>(true).text = caption;
                var position = (RectTransform)button.transform;
                position.anchorMin = position.anchorMax = new Vector2(.5f, 0);
                position.sizeDelta = new Vector2(184, 58);
                position.anchoredPosition = new Vector2((index - (buttons.Length - 1) * .5f) * 202, 65);
                button.onClick.AddListener(action);
                return button;
            }
        }

        public void Select(int index)
        {
            Selected = Mathf.Clamp(index, 0, buttons.Length - 1);
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].image.color = i == Selected ? selectedColors[i] : new Color(.12f, .19f, .3f);
        }

        public void HandleKeyboard()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) Select(Selected - 1);
            if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) Select(Selected + 1);
            if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) Submit();
        }

        public void Submit() => buttons[Selected].onClick.Invoke();
    }
}
