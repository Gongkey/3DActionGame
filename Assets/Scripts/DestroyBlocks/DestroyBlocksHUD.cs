using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeonArcade
{
    public sealed class DestroyBlocksHUD : MonoBehaviour
    {
        static readonly Color Background = new Color(.055f, .083f, .135f, 1);
        static readonly Color TextColor = new Color(.89f, .94f, 1);
        static readonly Color Muted = new Color(.58f, .69f, .78f);
        readonly Image[] segments = new Image[5], rims = new Image[5];
        readonly GameObject[] halos = new GameObject[5];
        readonly TMP_Text[] colorLabels = new TMP_Text[5];
        readonly TMP_Text[] bindingLabels = new TMP_Text[5];
        readonly string[] displayedBindings = new string[5];
        readonly TMP_Text[] powers = new TMP_Text[5];
        TMP_Text broken, time, notice, bombCount, pauseHint;
        RectTransform bombInventory;
        HealthBarFeedback healthBar;
        public float HealthOpacity => healthBar.Opacity;
        public float HealthShakeOffset => healthBar.ShakeOffset;
        public int HealthLossSegments => healthBar.LossCount;
        DestroyBlocksGame game;
        float noticeUntil;
        int lastSecond = -1;

        public static DestroyBlocksHUD Create(Transform parent, DestroyBlocksGame owner)
        {
            var panel = new GameObject("DestroyBlocks HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),typeof(GraphicRaycaster));
            panel.transform.SetParent(parent, false);
            panel.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = panel.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1280, 720);
            scale.matchWidthOrHeight = 0;
            var hud = panel.AddComponent<DestroyBlocksHUD>();
            hud.game = owner;
            hud.Build(panel.GetComponent<RectTransform>());
            panel.SetActive(false);
            return hud;
        }

        void Build(RectTransform screen)
        {
            pauseHint=ArcadeMenu.PauseHint(screen,TMP_Settings.defaultFontAsset,74);
            var stats = Box("Run Status", screen, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(22, -69), new Vector2(171, -17), Background);
            Caption(stats, "BLOCKS BROKEN", 12, Muted, 14, 29, 143, 48);
            broken = Caption(stats, "", 23, TextColor, 14, 1, 143, 32);
            var timer = Box("Elapsed", screen, Vector2.one, Vector2.one, new Vector2(-141, -69), new Vector2(-22, -17), Background);
            Caption(timer, "TIME", 12, Muted, 14, 29, 111, 48);
            time = Caption(timer, "", 23, TextColor, 14, 1, 111, 32);

            var track = Box("Health Track", screen, new Vector2(.29f, 1), new Vector2(.71f, 1),
                new Vector2(0, -64), new Vector2(0, -22), new Color(.12f, .015f, .025f, .35f));
            var fill = Box("Health Fill", track, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(1, .04f, .08f, .55f)).GetComponent<Image>();
            Caption(track, "HP", 16, TextColor, 14, 0, 64, 42);
            var health = Label(track, "Health", 20, TextColor);
            Place(health.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            health.alignment = TextAlignmentOptions.Center;
            healthBar = new HealthBarFeedback(game.Health, fill, health);

            var right = new Vector2(1, .52f);
            bombInventory = Box("Bomb Inventory", screen, right, right, new Vector2(-142, -24), new Vector2(-22, 24), Background);
            var icon = Box("Bomb Icon", bombInventory, Vector2.zero, Vector2.zero, new Vector2(5, 3), new Vector2(47, 45), Color.white).GetComponent<Image>();
            icon.sprite = Resources.Load<Sprite>("DestroyBlocksBombIcon");
            icon.preserveAspect = true;
            Caption(bombInventory, "BOMBS", 12, new Color(1, .79f, .33f), 53, 26, 116, 45);
            bombCount = Label(bombInventory, "Count", 22, TextColor);
            Place(bombCount.rectTransform, Vector2.zero, Vector2.one, new Vector2(53, 1), new Vector2(-3, -17));
            bombCount.enableAutoSizing = true;
            bombCount.fontSizeMin = 9;
            bombCount.fontSizeMax = 22;


            var rack = Box("Beam Selection", screen, Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 26), Background);
            var keyboardTexture = Resources.Load<Texture2D>("KeyBinding");
            foreach (int i in DestroyBlocksGame.UnlockOrder)
            {
                Color color = DestroyBlocksGame.BeamColor(i);
                var segment = Box(DestroyBlocksGame.ColorNames[i], rack, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, color);
                segments[i] = segment.GetComponent<Image>();
                segments[i].raycastTarget = false;
                var halo = ArcadeMenu.Rect("Selected glow",segment);
                Place(halo,Vector2.up,Vector2.one,Vector2.zero,Vector2.zero);
                halos[i] = halo.gameObject;
                for(int band=1; band<=4; band++)
                    Box("Glow",halo,Vector2.zero,Vector2.one,Vector2.zero,new Vector2(0,3*band),
                        new Color(color.r,color.g,color.b,.16f));
                Box("Edge Glow", segment, Vector2.up, Vector2.one, new Vector2(0, -5), Vector2.zero,
                    new Color(color.r, color.g, color.b, .24f));
                rims[i] = Box("Neon Edge", segment, Vector2.up, Vector2.one, new Vector2(0, -2), Vector2.zero, color).GetComponent<Image>();
                powers[i] = Label(segment, "Attack", 42, TextColor);
                var name = Label(segment, "Color", 14, TextColor);
                colorLabels[i] = name;
                name.text = DestroyBlocksGame.ColorNames[i];
                name.alignment = TextAlignmentOptions.MidlineLeft;
                Place(name.rectTransform, Vector2.zero, new Vector2(.5f,1), new Vector2(10,0), Vector2.zero);
                var keyboard = ArcadeMenu.Rect("Keyboard icon",segment).gameObject.AddComponent<RawImage>();
                keyboard.texture = keyboardTexture;
                keyboard.raycastTarget = false;
                Place(keyboard.rectTransform,Vector2.right,Vector2.right,new Vector2(-29,3),new Vector2(-9,23));
                var binding = Label(segment,"Selection key",14,TextColor);
                binding.alignment = TextAlignmentOptions.MidlineRight;
                Place(binding.rectTransform,new Vector2(.5f,0),Vector2.one,Vector2.zero,new Vector2(-34,0));
                bindingLabels[i] = binding;
                Place(powers[i].rectTransform, Vector2.up, Vector2.one, new Vector2(4,8), new Vector2(-4,64));
                powers[i].alignment = TextAlignmentOptions.Center;
                powers[i].fontStyle = FontStyles.Bold;
                powers[i].enableAutoSizing = false;
                powers[i].textWrappingMode = TextWrappingModes.NoWrap;
            }
            var bottom = new Vector2(.5f, 0);
            notice = Label(screen, "Impact", 19, TextColor);
            Place(notice.rectTransform, bottom, bottom, new Vector2(-260, 99), new Vector2(260, 127));
            notice.alignment = TextAlignmentOptions.Center;
            notice.fontStyle = FontStyles.Bold;
            notice.enabled = false;
        }

        internal RectTransform RewardTarget(int color) => powers[color].rectTransform;

        internal void Refresh()
        {
            RefreshHealth();
            broken.text = game.DestroyedBlocks.ToString();
            int visible = game.AvailableColors(game.Elapsed);
            for (int slot = 0; slot < DestroyBlocksGame.UnlockOrder.Length; slot++)
            {
                int i = DestroyBlocksGame.UnlockOrder[slot];
                var segment = segments[i];
                segment.gameObject.SetActive(slot < visible);
                if (slot >= visible) continue;
                Place(segment.rectTransform, new Vector2((float)slot / visible, 0), new Vector2((float)(slot + 1) / visible, 1),
                    Vector2.zero, Vector2.zero);
                bool selected = i == game.SelectedColor;
                Color color = DestroyBlocksGame.BeamColor(i);
                halos[i].SetActive(selected);
                segment.color = selected ? Color.Lerp(color, Color.white, .28f) : Color.Lerp(Color.black, color, .26f);
                rims[i].color = selected ? Color.Lerp(color, Color.white, .60f) : Color.Lerp(Color.black, color, .72f);
                colorLabels[i].color = selected && (i == 1 || i == 2) ? new Color(.04f, .07f, .10f) : TextColor;
                bindingLabels[i].color = colorLabels[i].color;
                powers[i].text = game.AttackPower(i).ToString();
                powers[i].color = segment.color;
            }
            bombCount.text = game.Bombs.Count.ToString();
            UpdateTimer();
        }

        // The original HUD shakes by its 144-unit score font size on a 1600-wide reference canvas.
        void RefreshHealth() => healthBar.Refresh(Time.time, 144f * 1280f / 1600f);

        internal void Notify(string message, Color color)
        {
            notice.enabled = true;
            notice.text = message;
            notice.color = Color.Lerp(color, Color.white, .42f);
            noticeUntil = Time.time + 1.2f;
        }

        void LateUpdate()
        {
            pauseHint.enabled=game.IsRunning && !game.IsPaused;
            for (int slot = 0; slot < PlayBindings.BeamKeys.Length; slot++)
            {
                int color = DestroyBlocksGame.UnlockOrder[slot];
                string binding = PlayBindings.Value(PlayBindings.BeamKeys[slot]);
                if (displayedBindings[color] == binding) continue;
                displayedBindings[color] = binding;
                bindingLabels[color].text = PlayBindings.Display(binding);
            }
            RefreshHealth();
            UpdateTimer();
            if (notice.enabled && Time.time >= noticeUntil) notice.enabled = false;
        }

        void OnDestroy() => healthBar?.Detach();

        void UpdateTimer()
        {
            int second = Mathf.FloorToInt(game.Elapsed);
            if (second == lastSecond) return;
            lastSecond = second;
            time.text = $"{second / 60:00}:{second % 60:00}";
        }

        static RectTransform Box(string name, RectTransform parent, Vector2 minAnchor, Vector2 maxAnchor,
            Vector2 low, Vector2 high, Color fill)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = fill;
            image.raycastTarget = false;
            Place(image.rectTransform, minAnchor, maxAnchor, low, high);
            return image.rectTransform;
        }

        static void Place(RectTransform rect, Vector2 minAnchor, Vector2 maxAnchor, Vector2 low, Vector2 high)
        {
            rect.anchorMin = minAnchor;
            rect.anchorMax = maxAnchor;
            rect.offsetMin = low;
            rect.offsetMax = high;
        }

        static TMP_Text Caption(RectTransform parent, string value, float size, Color color, float x, float y, float right, float top)
        {
            var label = Label(parent, string.IsNullOrEmpty(value) ? "Value" : value, size, color);
            label.text = value;
            Place(label.rectTransform, Vector2.zero, Vector2.zero, new Vector2(x, y), new Vector2(right, top));
            return label;
        }

        static TMP_Text Label(RectTransform parent, string name, float size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent, false);
            text.font = TMP_Settings.defaultFontAsset;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }
    }
}
