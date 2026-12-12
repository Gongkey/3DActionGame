using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
namespace NeonArcade
{
    internal enum PlayAction { Fire,Bomb,Red,Blue,Yellow,Green,Purple,RunForward,RunBackward,RunLeft,RunRight,RunJump,RunZoomIn,RunZoomOut,RunFire,RunBomb }
    internal static class PlayBindings
    {
        internal static readonly string[] Labels={"Fire beam","Aim / release bomb","Red beam","Blue beam","Yellow beam","Green beam","Purple beam","Forward","Backward","Left","Right","Jump / fast landing","Zoom in","Zoom out","Fire laser","Use shockwave bomb"};
        static readonly string[] Defaults={"Mouse left","Mouse right","Digit1","Digit2","Digit3","Digit4","Digit5","W","S","A","D","Mouse right","Wheel up","Wheel down","Mouse left","Space"};
        static readonly Key[] Arrows={Key.UpArrow,Key.DownArrow,Key.LeftArrow,Key.RightArrow};
        static readonly string[] values=new string[Defaults.Length];
        internal static readonly PlayAction[] BeamKeys={PlayAction.Red,PlayAction.Blue,PlayAction.Yellow,PlayAction.Green,PlayAction.Purple};
        internal static bool IsBeamKey(int i)=>i>=(int)PlayAction.Red && i<=(int)PlayAction.Purple;
        static string Pref(int i)=>(i<(int)PlayAction.RunForward?"DestroyBlocks.":"PushRunning.")+(PlayAction)i;
        static bool runnerBindingsChecked;
        internal static string Value(PlayAction a)
        {
            if(!runnerBindingsChecked && (a==PlayAction.RunJump || a==PlayAction.RunBomb)){
                runnerBindingsChecked=true;
                const string version="PushRunning.JumpBombLayoutV2";
                if(!PlayerPrefs.HasKey(version)){
                    string jump=Pref((int)PlayAction.RunJump),bomb=Pref((int)PlayAction.RunBomb);
                    string oldJump=PlayerPrefs.GetString(jump,"Space"),oldBomb=PlayerPrefs.GetString(bomb,"Mouse right");
                    if(oldJump=="Space" && oldBomb=="Mouse right"){
                        PlayerPrefs.DeleteKey(jump);PlayerPrefs.DeleteKey(bomb);
                    }else{
                        PlayerPrefs.SetString(jump,oldJump);PlayerPrefs.SetString(bomb,oldBomb);
                    }
                    PlayerPrefs.SetInt(version,1);PlayerPrefs.Save();
                }
            }
            return values[(int)a]??=PlayerPrefs.GetString(Pref((int)a),Defaults[(int)a]);
        }
        internal static string Display(string code)=>code.StartsWith("Digit")?code.Substring(5):code;
        internal static string BeamCode(Key key)
        {
            string name=key.ToString();
            if(name.Length==1 && name[0]>='A' && name[0]<='Z')return name;
            if(name.StartsWith("Digit") || (name.StartsWith("Numpad") && name.Length==7 && char.IsDigit(name[6])))
                return "Digit"+name[name.Length-1];
            switch(key){
                case Key.Space:return "Space";
                case Key.Enter:case Key.NumpadEnter:return "Enter";
                case Key.LeftShift:case Key.RightShift:return "Shift";
                case Key.LeftCtrl:case Key.RightCtrl:return "Ctrl";
                default:return null;
            }
        }
        internal static bool AlsoUses(int action,string binding,string other)
        {
            if(IsBeamKey(action) && Enum.TryParse<Key>(other,out var key))
                return BeamCode(key)==binding;
            int direction=action-(int)PlayAction.RunForward;
            return direction>=0 && direction<Arrows.Length && binding==Defaults[action] &&
                other==Arrows[direction].ToString();
        }
        internal static bool BeamPressed(string code)
        {
            var kb=Keyboard.current;
            if(kb==null)return false;
            if(code=="Shift")return kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
            if(code=="Ctrl")return kb.leftCtrlKey.wasPressedThisFrame || kb.rightCtrlKey.wasPressedThisFrame;
            if(code=="Enter" && kb.numpadEnterKey.wasPressedThisFrame)return true;
            if(code.StartsWith("Digit") && Enum.TryParse<Key>("Numpad"+code.Substring(5),out var pad) && kb[pad].wasPressedThisFrame)return true;
            return Button(code)?.wasPressedThisFrame==true;
        }
        internal static void Bind(PlayAction a,string v){values[(int)a]=v;PlayerPrefs.SetString(Pref((int)a),v);}
        static ButtonControl Button(string v)
        {
            switch(v){case "Mouse left":return Mouse.current?.leftButton;case "Mouse right":return Mouse.current?.rightButton;case "Mouse middle":return Mouse.current?.middleButton;}
            return Enum.TryParse<Key>(v,out var k)&&k!=Key.None?Keyboard.current?[k]:null;
        }
        internal static float Scroll=>Mouse.current?.scroll.ReadValue().y??0;
        internal static bool Read(PlayAction a,bool press=false,bool release=false)
        {
            string v=Value(a);
            if(v=="Wheel up")return Scroll>0;
            if(v=="Wheel down")return Scroll<0;
            bool Test(ButtonControl b)=>b!=null&&(release?b.wasReleasedThisFrame:press?b.wasPressedThisFrame:b.isPressed);
            int i=(int)a;
            if(i>=(int)PlayAction.RunForward && i<=(int)PlayAction.RunRight && v==Defaults[i] && Test(Keyboard.current?[Arrows[i-(int)PlayAction.RunForward]]))return true;
            return Test(Button(v));
        }
        internal static string Capture(InputEventPtr input, InputDevice device)
        {
            if (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>()) return null;
            if (device is Mouse mouse && mouse.scroll.ReadValueFromEvent(input,out var scroll) && scroll.y!=0)
                return scroll.y>0 ? "Wheel up" : "Wheel down";
            foreach (var control in input.EnumerateChangedControls(device))
            {
                if (!(control is ButtonControl button) || !button.ReadValueFromEvent(input,out var value) || value<.5f) continue;
                if (button is KeyControl key) return key.keyCode.ToString();
                if (device is Mouse m)
                {
                    if (button==m.leftButton) return "Mouse left";
                    if (button==m.rightButton) return "Mouse right";
                    if (button==m.middleButton) return "Mouse middle";
                }
            }
            return null;
        }
    }
}
