using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace NeonArcade
{
    internal sealed class BindingClick : MonoBehaviour, IPointerClickHandler
    {
        internal System.Action clicked;
        public void OnPointerClick(PointerEventData data)
        {
            if(data.button==PointerEventData.InputButton.Left)clicked?.Invoke();
        }
    }
    internal sealed class ControlSettings:MonoBehaviour
    {
        static ControlSettings opened;
        static int closedFrame=-1;
        internal static bool Blocking=>opened!=null||Time.frameCount==closedFrame;
        TMP_Text prompt,warning;
        float hideWarningAt;
        RectTransform list;
        ScrollRect scroll;
        TMP_FontAsset font;
        System.Action<float> music;
        bool destroyBlocks,chooseGame,pushRunning;
        int listening=-1,listenFrame;
        static void Icon(RectTransform parent,string resource,float x,float side)
        {
            var rect=ArcadeMenu.Rect(resource,parent);
            rect.anchoredPosition=new Vector2(x,0);rect.sizeDelta=Vector2.one*side;
            var icon=rect.gameObject.AddComponent<RawImage>();
            icon.texture=Resources.Load<Texture2D>(resource);icon.raycastTarget=false;
        }
        internal static void Gear(RectTransform parent,TMP_FontAsset font,bool main,bool destroyBlocks,System.Action<float> music, RectTransform dialog=null,bool runner=false)
        {
            var button=GameMenuOptions.Button(dialog!=null?dialog:parent,"Settings",font,Vector2.zero,new Vector2(72,72),ArcadeMenu.ButtonBlue,()=>{
                var panel=ArcadeMenu.Backdrop("Control Settings",parent,1);
                var settings=panel.gameObject.AddComponent<ControlSettings>();
                settings.pushRunning=runner;settings.font=font;settings.music=music;settings.chooseGame=main;
                opened=settings;settings.Build(destroyBlocks);
            });
            button.GetComponentInChildren<TMP_Text>().enabled=false;
            var r=(RectTransform)button.transform;
            r.anchorMin=r.anchorMax=Vector2.one;
            r.anchoredPosition=main?new Vector2(-65,-65):new Vector2(-48,-48);
            Icon(r,"SettingsGear",0,43);
        }
        string pendingInput,modifier;
        RectTransform editing;
        bool cancelClick;
        bool InsideBinding(Vector2 position)=>RectTransformUtility.RectangleContainsScreenPoint(editing,position) &&
            RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport,position);
        void OnInput(UnityEngine.InputSystem.LowLevel.InputEventPtr input, InputDevice device)
        {
            if(listening<0 || cancelClick || pendingInput!=null)return;
            string code=PlayBindings.Capture(input,device);
            if(device is Mouse mouse && code!=null && code.StartsWith("Mouse")){
                Vector2 point=mouse.position.ReadValueFromEvent(input,out var pos)?pos:mouse.position.ReadValue();
                if(!InsideBinding(point)){cancelClick=true;return;}
            }
            if(!PlayBindings.IsBeamKey(listening) || code=="Escape"){pendingInput=code;return;}
            if(!(device is Keyboard kb))return;
            if(!input.IsA<UnityEngine.InputSystem.LowLevel.StateEvent>() && !input.IsA<UnityEngine.InputSystem.LowLevel.DeltaStateEvent>())return;
            foreach(var control in input.EnumerateChangedControls(kb))
            {
                if(!(control is KeyControl key) || !key.ReadValueFromEvent(input,out var value))continue;
                string candidate=PlayBindings.BeamCode(key.keyCode);
                if(candidate==null)continue;
                if(candidate=="Shift" || candidate=="Ctrl"){
                    if(value>=.5f)modifier=candidate;
                    else if(modifier==candidate)pendingInput=candidate;
                }else if(value>=.5f){pendingInput=candidate;modifier=null;return;}
            }
        }
        void OnEnable()=>InputSystem.onEvent+=OnInput;
        void OnDisable()=>InputSystem.onEvent-=OnInput;
        CanvasGroup interaction;
        GameMenuOptions.Draft draft;
        void Build(bool game)
        {
            draft=new GameMenuOptions.Draft();
            interaction=gameObject.AddComponent<CanvasGroup>();
            destroyBlocks=game;
            var root=(RectTransform)transform;
            ArcadeMenu.Label(root,"Title","Settings",font,52,new Vector2(0,330),new Vector2(850,78));
            var viewport=ArcadeMenu.Rect("Options",root);
            ArcadeMenu.Stretch(viewport);
            viewport.offsetMin=new Vector2(10,125);viewport.offsetMax=new Vector2(-10,-160);
            viewport.gameObject.AddComponent<Image>().color=Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal=false;scroll.scrollSensitivity=48;scroll.viewport=viewport;scroll.movementType=ScrollRect.MovementType.Clamped;
            list=ArcadeMenu.Rect("Controls",viewport);
            list.anchorMin=new Vector2(0,1);list.anchorMax=Vector2.one;list.pivot=new Vector2(.5f,1);
            scroll.content=list;
            GameMenuOptions.Button(root,"Save",font,new Vector2(-120,-330),new Vector2(200,65),ArcadeMenu.ButtonBlue,Save);
            GameMenuOptions.Button(root,"Back",font,new Vector2(120,-330),new Vector2(200,65),ArcadeMenu.ButtonBlue,Close);
            var banner=ArcadeMenu.Rect("Binding warning banner",root);
            banner.anchorMin=new Vector2(.1f,.5f);
            banner.anchorMax=new Vector2(.9f,.5f);
            banner.sizeDelta=new Vector2(0,86);
            var background=banner.gameObject.AddComponent<Image>();
            background.color=new Color(.25f,.025f,.04f,.98f);
            background.raycastTarget=false;
            warning=ArcadeMenu.Label(banner,"Binding warning","",font,28,Vector2.zero,Vector2.zero);
            ArcadeMenu.Stretch(warning.rectTransform);
            warning.margin=new Vector4(14,4,14,4);
            warning.enableAutoSizing=true;
            warning.fontSizeMin=16;
            warning.fontSizeMax=28;
            warning.color=new Color(1,.72f,.72f);
            banner.gameObject.SetActive(false);
            Populate();
        }
        int FindConflict(int index,int start,int end)
        {
            string binding=draft.bindings[index];
            for(int other=start;other<end;other++){
                if(other==index)continue;
                string candidate=draft.bindings[other];
                if(binding==candidate || PlayBindings.AlsoUses(index,binding,candidate) ||
                    PlayBindings.AlsoUses(other,candidate,binding))return other;
            }
            return -1;
        }
        void ShowConflict(int first,int second)
        {
            string game=first<(int)PlayAction.RunForward?"DestroyBlocks":"PushRunning";
            warning.text=$"Duplicate input in {game}\n{PlayBindings.Labels[first]} and {PlayBindings.Labels[second]}";
            warning.transform.parent.gameObject.SetActive(true);
            hideWarningAt=Time.unscaledTime+2f;
        }
        void Save()
        {
            int split=(int)PlayAction.RunForward;
            int start=chooseGame || destroyBlocks?0:split;
            int end=chooseGame || pushRunning?draft.bindings.Length:split;
            for(int i=start;i<end;i++){
                int j=FindConflict(i,i+1,i<split?split:end);
                if(j<0)continue;
                ShowConflict(i,j);
                return;
            }
            draft.Save();
            music?.Invoke(GameMenuOptions.MusicVolume);
            Close();
        }
        void Populate()
        {
            listening=-1;
            interaction.interactable=true;
            foreach(Transform child in list){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            int start=pushRunning?(int)PlayAction.RunForward:0;
            int end=pushRunning?PlayBindings.Labels.Length:(int)PlayAction.RunForward;
            float height=519+(end-start)*82-(pushRunning?84:0);
            list.sizeDelta=new Vector2(0,height);
            float y=height*.5f-55;
            if(chooseGame)
            {
                foreach(bool d in new[]{true,false})
                    GameMenuOptions.Button(list,d?"DestroyBlocks":"PushRunning",font,new Vector2(d?-160:160,y),new Vector2(286,58),d==destroyBlocks?ArcadeMenu.ButtonBlue:new Color(.15f,.22f,.3f),()=>{destroyBlocks=d;pushRunning=!d;Populate();});
            }
            else ArcadeMenu.Label(list,"Game",pushRunning?"PushRunning":"DestroyBlocks",font,36,new Vector2(0,y),new Vector2(900,60));
            if(destroyBlocks)GameMenuOptions.MoveDistanceControl(list,font,y-85,draft);
            if(pushRunning)y+=84;
            GameMenuOptions.VolumeControl(list,font,y-169,draft,false);
            GameMenuOptions.VolumeControl(list,font,y-253,draft,true);
            prompt=ArcadeMenu.Label(list,"Input",pushRunning?"Select an input to change it":"Move: mouse    •    Select a beam with its assigned key",font,23,new Vector2(0,y-329),new Vector2(1000,64));
            for(int i=start;i<end;i++)
            {
                int index=i;float row=y-411-(i-start)*82;
                bool conflict=FindConflict(i,start,end)>=0;
                var actionLabel=ArcadeMenu.Label(list,"Action",PlayBindings.Labels[i],font,25,new Vector2(-185,row),new Vector2(360,62));
                if(conflict)actionLabel.color=new Color(1,.4f,.36f);
                string code=draft.bindings[i];
                var button=GameMenuOptions.Button(list,PlayBindings.Display(code),font,new Vector2(170,row),new Vector2(285,60),conflict?new Color(.62f,.075f,.10f):ArcadeMenu.ButtonBlue,()=>{});
                button.gameObject.AddComponent<BindingClick>().clicked=()=>{
                    if(listening>=0)return;
                    pendingInput=modifier=null;cancelClick=false;listening=index;listenFrame=Time.frameCount;
                    editing=(RectTransform)button.transform;
                    button.GetComponentInChildren<TMP_Text>().text="";
                    prompt.text=PlayBindings.IsBeamKey(index)?"Press a letter, number, Space, Enter, Shift or Ctrl":"Press a key, or use the mouse inside the field";
                    interaction.interactable=false;scroll.enabled=false;EventSystem.current?.SetSelectedGameObject(null);
                };
                Icon((RectTransform)button.transform,code.StartsWith("Mouse")||code.StartsWith("Wheel")?"MouseBinding":"KeyBinding",-113,26);
            }
            scroll.enabled=true;
        }
        void Update()
        {
            var banner=warning.transform.parent.gameObject;
            if(banner.activeSelf && Time.unscaledTime>=hideWarningAt)banner.SetActive(false);
            if(listening>=0)
            {
                if(Time.frameCount<=listenFrame)return;
                if(cancelClick){
                    var mouse=Mouse.current;
                    if(mouse==null || !(mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed))Populate();
                    return;
                }
                if(pendingInput=="Escape"){Populate();return;}
                var code=pendingInput;
                if(code==null)return;
                int index=listening;
                draft.bindings[index]=code;
                Populate();
                int split=(int)PlayAction.RunForward;
                int other=FindConflict(index,index<split?0:split,index<split?split:draft.bindings.Length);
                if(other>=0)ShowConflict(index,other);
                else banner.SetActive(false);
            }
            else if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)Close();
        }
        void Close(){closedFrame=Time.frameCount;opened=null;gameObject.SetActive(false);Destroy(gameObject);}
    }
}
