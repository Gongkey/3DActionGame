using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NeonArcade
{
    internal static class GameMenuOptions
    {
        const string Key = "DestroyBlocks.MoveDistance";
        const string MusicKey = "Gameplay.MusicPercent";
        const string EffectsKey = "Gameplay.EffectsPercent";
        static int MusicPercent => Mathf.Clamp(PlayerPrefs.GetInt(MusicKey,20),0,100);
        public static float MusicVolume => MusicPercent / 200f;
        public static float EffectsVolume => Mathf.Clamp(PlayerPrefs.GetInt(EffectsKey,100),0,100) / 100f;
        internal static event System.Action<float> EffectsVolumeChanged;
        public static float MoveDistance { get; private set; } = Mathf.Clamp(PlayerPrefs.GetFloat(Key, PlayerPrefs.GetFloat("MouseSensitivity", 2f)), .5f, 5f);

        public static Button Button(Transform parent, string caption, TMP_FontAsset font, Vector2 position, Vector2 size, Color tint, UnityAction click)
        {
            var button = ArcadeMenu.PlayButton(parent, caption, caption, font, position, tint, click);
            ((RectTransform)button.transform).sizeDelta = size;
            var label = button.GetComponentInChildren<TMP_Text>();
            ArcadeMenu.Stretch(label.rectTransform);
            label.fontSizeMin = 16;
            label.fontSizeMax = size.y < 90 ? 26 : 50;
            return button;
        }

        internal sealed class Draft
        {
            internal float move = MoveDistance;
            internal int volume = MusicPercent;
            internal int effects = Mathf.RoundToInt(EffectsVolume * 100);
            internal readonly string[] bindings = System.Array.ConvertAll(
                (PlayAction[])System.Enum.GetValues(typeof(PlayAction)), PlayBindings.Value);

            internal void Save()
            {
                MoveDistance = move;
                PlayerPrefs.SetFloat(Key, move);
                PlayerPrefs.SetInt(MusicKey, volume);
                PlayerPrefs.SetInt(EffectsKey, effects);
                EffectsVolumeChanged?.Invoke(effects / 100f);
                for (int i = 0; i < bindings.Length; i++)
                    if (bindings[i] != PlayBindings.Value((PlayAction)i))
                        PlayBindings.Bind((PlayAction)i, bindings[i]);
                PlayerPrefs.Save();
            }
        }

        public static void MoveDistanceControl(Transform parent, TMP_FontAsset font, float y, Draft draft)
        {
            var label = ArcadeMenu.Label(parent, "Move Distance", "", font, 28, new Vector2(0,y), new Vector2(400,60));
            void Adjust(float delta)
            {
                draft.move = Mathf.Clamp(draft.move + delta,.5f,5f);
                label.text = $"Move distance   {draft.move:0.##}×";
            }
            label.text = $"Move distance   {draft.move:0.##}×";
            foreach (int sign in new[]{-1,1})
                Button(parent,sign < 0 ? "−" : "+",font,new Vector2(sign*245,y),new Vector2(68,50),ArcadeMenu.ButtonBlue,()=>Adjust(sign*.25f));
        }

        public static void VolumeControl(Transform parent, TMP_FontAsset font, float y, Draft draft, bool effects)
        {
            string title = effects ? "Sound effects" : "Music volume";
            var row = ArcadeMenu.Rect(effects ? "Effects Volume" : "Music Volume", parent);
            row.anchoredPosition = new Vector2(0, y);
            var label = ArcadeMenu.Label(row, "Level", "", font, 28, Vector2.zero, new Vector2(400,60));
            int percent = effects ? draft.effects : draft.volume;
            label.text = $"{title}   {percent}%";
            foreach (int sign in new[]{-1,1})
                Button(row, sign < 0 ? "−" : "+", font, new Vector2(sign*245,0), new Vector2(68,50), ArcadeMenu.ButtonBlue, () => {
                    percent = Mathf.Clamp(percent + sign * 10, 0, 100);
                    if (effects) draft.effects = percent;
                    else draft.volume = percent;
                    label.text = $"{title}   {percent}%";
                });
        }

        static RectTransform Picture(Transform parent, string resource)
        {
            var rect = ArcadeMenu.Rect(resource,parent);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>(resource);
            image.raycastTarget = false;
            return rect;
        }

        public static GameObject BuildPicker(RectTransform picker, TMP_FontAsset font)
        {
            var help = ArcadeMenu.Backdrop("Game Instructions",picker,.98f);
            ArcadeMenu.Label(help,"Game","Destroy the giant block",font,52,new Vector2(0,174),new Vector2(1180,78));
            var guide = Picture(help,"DestroyBlocksGuide");
            guide.sizeDelta = new Vector2(1000,530);
            var beamGuide=ArcadeMenu.Rect("Beam keys",guide);
            beamGuide.anchoredPosition=new Vector2(335,25);
            beamGuide.sizeDelta=new Vector2(300,145);
            beamGuide.gameObject.AddComponent<Image>().color=Color.black;
            var beamHint=ArcadeMenu.Label(beamGuide,"Keys","",font,28,Vector2.zero,beamGuide.sizeDelta);
            var target = Picture(help,"DestroyBlocksTarget");
            target.sizeDelta = new Vector2(1000,150);
            target.anchoredPosition = new Vector2(0,315);
            Button(help,"Back",font,new Vector2(0,-330),new Vector2(200,66),ArcadeMenu.ButtonBlue,()=>help.gameObject.SetActive(false));
            help.gameObject.SetActive(false);
            var title = ArcadeMenu.Label(picker,"Title","3DActionGame",font,76,Vector2.zero,new Vector2(860,82));
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(.5f,1);
            title.rectTransform.anchoredPosition = new Vector2(0,-44);
            title.fontStyle = FontStyles.Bold;
            title.color = Color.yellow;
            var subtitle = ArcadeMenu.Label(picker,"Subtitle","Choice the game",font,34,Vector2.zero,new Vector2(620,42));
            subtitle.rectTransform.anchorMin = subtitle.rectTransform.anchorMax = new Vector2(.5f,1);
            subtitle.rectTransform.anchoredPosition = new Vector2(0,-106);
            var selection=ArcadeMenu.Rect("Game Selection Area",picker);
            ArcadeMenu.Stretch(selection);
            selection.offsetMin=new Vector2(24,24);
            selection.offsetMax=new Vector2(-24,-132);
            var games=ArcadeMenu.Rect("Games",selection);
            var fit=games.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio=1500f/650f;

            void Place(RectTransform item,float x,float y,float width,float height)
            {
                item.anchorMin=new Vector2((x-width/2)/750f,(y-height/2)/650f);
                item.anchorMax=new Vector2((x+width/2)/750f,(y+height/2)/650f);
                item.offsetMin=item.offsetMax=Vector2.zero;
            }
            void GameColumn(string scene,bool left,UnityAction showInfo)
            {
                var column=ArcadeMenu.Rect(scene+" column",games);
                column.anchorMin=new Vector2(left?0:.5f,0);
                column.anchorMax=new Vector2(left?.5f:1,1);
                column.offsetMin=column.offsetMax=Vector2.zero;
                var name=ArcadeMenu.Label(column,scene+" Title",scene,font,70,Vector2.zero,Vector2.zero);
                name.fontStyle=left?FontStyles.Bold:FontStyles.Normal;
                name.enableAutoSizing=true;
                name.fontSizeMin=16;
                name.fontSizeMax=70;
                Place(name.rectTransform,375,598,700,90);
                Place(Picture(column,scene+"Preview"),375,355,640,360);
                var play=Button(column,"Play",font,Vector2.zero,new Vector2(400,80),ArcadeMenu.ButtonBlue,
                    ()=>UnityEngine.SceneManagement.SceneManager.LoadScene(scene));
                play.name=scene+" Play";
                Place((RectTransform)play.transform,375,112,400,80);
                var info=Button(column,"Game Info",font,Vector2.zero,new Vector2(200,48),new Color(.74f,.055f,.09f),showInfo);
                Place((RectTransform)info.transform,375,32,200,48);
            }
            RectTransform runnerHelp=null;
            TMP_Text controls=null;
            GameColumn("PushRunning",true,OpenRunnerGuide);
            GameColumn("DestroyBlocks",false,()=>{
                var keys=System.Array.ConvertAll(PlayBindings.BeamKeys,action=>PlayBindings.Display(PlayBindings.Value(action)));
                beamHint.text=string.Join("   ",keys)+"\nSelect beam color";
                help.gameObject.SetActive(true);
                help.SetAsLastSibling();
            });
            void OpenRunnerGuide()
            {
                if(runnerHelp==null)
                {
                    runnerHelp=ArcadeMenu.Backdrop("PushRunning Instructions",picker,.98f);
                    ArcadeMenu.Label(runnerHelp,"Objective","Reach the finish before the spikes catch you",font,43,
                        new Vector2(0,330),new Vector2(1060,64));
                    controls=ArcadeMenu.Label(runnerHelp,"Controls","",font,21,new Vector2(0,272),new Vector2(1060,50));
                    var icons=Resources.Load<Texture2D>("PushRunningGuideIcons");
                    void Entry(int column,int row,string title,string description,string resource=null,Color? titleColor=null)
                    {
                        float x=column==0?-246:246, y=209-row*84;
                        var icon=ArcadeMenu.Rect(title+" icon",runnerHelp);
                        icon.anchoredPosition=new Vector2(x-181,y);
                        icon.sizeDelta=Vector2.one*78;
                        var image=icon.gameObject.AddComponent<RawImage>();
                        image.raycastTarget=false;
                        image.texture=resource!=null?Resources.Load<Texture2D>(resource):icons;
                        if(resource==null)image.uvRect=new Rect(column*.5f,(4-row)*.2f,.5f,.2f);
                        var name=ArcadeMenu.Label(runnerHelp,title,title,font,26,new Vector2(x+47,y+17),new Vector2(350,34));
                        name.color=titleColor ?? Color.yellow;
                        name.alignment=TextAlignmentOptions.Left;
                        var body=ArcadeMenu.Label(runnerHelp,title+" description",description,font,20,new Vector2(x+47,y-18),new Vector2(350,54));
                        body.alignment=TextAlignmentOptions.Left;
                    }
                    Entry(0,0,"Number wall","Spend energy to push it faster.\nAt zero, the finish opens.");
                    Entry(1,0,"Spike wall","It follows from behind.\nTouch the spikes and the run ends.",titleColor:new Color32(255,68,87,255));
                    Entry(0,1,"Demon block","Shoot to break it. Touching it\nknocks you back 5 tiles.");
                    Entry(1,1,"Finish line","Land on a checkered tile to win.",titleColor:new Color32(120,255,203,255));
                    Entry(0,2,"Diamond","+3 energy");
                    Entry(1,2,"Star","+10 energy");
                    Entry(0,3,"Magnet","Pulls nearby items to you for 3s.");
                    Entry(1,3,"Shockwave bomb","Blasts nearby tiles, blocks and items.","PushRunningBombIcon");
                    Entry(0,4,"Speed tile","Step on it for a forward boost.");
                    Entry(1,4,"Jump tile","Step on it to spring into the air.");
                    Entry(0,5,"Ray gun","Spend energy to break demon blocks\nor push the number wall.","PushRunningRayGunIcon");
                    Button(runnerHelp,"Back",font,new Vector2(0,-330),new Vector2(200,66),ArcadeMenu.ButtonBlue,
                        ()=>runnerHelp.gameObject.SetActive(false));
                }
                string Key(PlayAction action)=>PlayBindings.Display(PlayBindings.Value(action));
                controls.text=$"Move  {Key(PlayAction.RunForward)} / {Key(PlayAction.RunLeft)} / {Key(PlayAction.RunBackward)} / {Key(PlayAction.RunRight)}     Aim  Mouse     Fire  {Key(PlayAction.RunFire)}     Jump  {Key(PlayAction.RunJump)}";
                runnerHelp.SetAsLastSibling();
                runnerHelp.gameObject.SetActive(true);
            }
            var quit = Button(picker,"Game Exit",font,Vector2.zero,new Vector2(180,62),new Color(.65f,.09f,.13f),MainMenu.ExitApplication);
            var quitRect = (RectTransform)quit.transform;
            quitRect.anchorMin = quitRect.anchorMax = Vector2.one;
            quitRect.anchoredPosition = new Vector2(-225,-65);
            ControlSettings.Gear(picker,font,true,true,null);
            return help.gameObject;
        }
    }
}


