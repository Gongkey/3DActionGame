using UnityEngine;
namespace NeonArcade
{
    public enum TileColor { Red, Orange, Yellow, Green, Blue }
    [RequireComponent(typeof(BoxCollider),typeof(MeshRenderer))]
    public sealed class TileController : MonoBehaviour
    {
        [SerializeField] TileColor color;
        public Material[] palette;
        public TileColor Color=>color;
        public TileColor DisplayColor {get;private set;}
        public int Revision {get;private set;}
        MeshRenderer cachedRenderer;
        MaterialPropertyBlock glowBlock;
        public float LabelOpacity {get;private set;}=1;
        public float TransitionBlend {get;private set;}
        public bool GreenConsumed {get;private set;}
        public float SpeedSpinStarted {get;private set;}=-100;
        
        public bool IsFloor {get;private set;}=true;
        internal bool IsStartingTile {get;private set;}
        public bool IsNeutral => !IsFloor || IsStartingTile;
        internal void SetFloor(bool floor)
        {
            if (IsFloor == floor) return;
            IsFloor = floor;
            Revision++;
            firedAt = jumpedAt = SpeedSpinStarted = -100;
            lastStepped = float.NegativeInfinity;
            ShowPreview(false,color);
        }
        public void SetNeutral() {IsStartingTile=true;ShowPreview(false,color);}
        internal bool HasGravityPreview {get;private set;}
        internal void ShowGravityPreview(TileColor next)
        {
            if (HasGravityPreview && DisplayColor == next) return;
            HasGravityPreview = true;
            DisplayColor = next;
            if(cachedRenderer==null)cachedRenderer=GetComponent<MeshRenderer>();
            cachedRenderer.sharedMaterial = palette[(int)next];
            tint = palette[(int)next].GetColor("_BaseColor");
            redFace = next == TileColor.Red ? 1 : 0;
            LabelOpacity = 1;
            LateUpdate();
        }
        bool transitioning;
        float transitionElapsed;
        float firedAt=-100;
        public float FireDuration=>color==TileColor.Red?2.5f:1.2f;
        public bool FireBurst=>(color==TileColor.Red || color==TileColor.Orange) && Time.time-firedAt<FireDuration;
        public float FireIntensity=>FireBurst?1-Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.time-firedAt-(FireDuration-.35f))/.35f)):0;
        public Vector3 FireNormal {get;private set;}
        float jumpedAt=-100;
        public float JumpGlow=>Mathf.Clamp01(1-(Time.time-jumpedAt)/.5f);
        public float EdgeBrightness=>transitioning?.05f:1;
        float redFace;
        Color tint;
        float lastStepped=float.NegativeInfinity;
        public float StepGlow=>Mathf.Clamp01(1-(Time.time-lastStepped));
        public void MarkStepped() {lastStepped=Time.time;enabled=true;}
        void LateUpdate()
        {
            if(cachedRenderer==null) cachedRenderer=GetComponent<MeshRenderer>();
            if (!cachedRenderer || !cachedRenderer.sharedMaterial || !cachedRenderer.sharedMaterial.HasProperty("_LabelTex")) return;
            if(glowBlock==null) glowBlock=new MaterialPropertyBlock();
            glowBlock.SetFloat("_StepGlow",StepGlow);
            glowBlock.SetFloat("_Neutral",IsNeutral?1-TransitionBlend:0);
            glowBlock.SetFloat("_GravityPreview", HasGravityPreview ? 1 : 0);
            glowBlock.SetFloat("_YellowFace",HasGravityPreview ? (DisplayColor==TileColor.Yellow?1:0) : Mathf.Lerp(color==TileColor.Yellow?1:0,DisplayColor==TileColor.Yellow?1:0,TransitionBlend));
            glowBlock.SetFloat("_JumpStarted",jumpedAt);
            glowBlock.SetFloat("_FireBurst",FireIntensity);
            glowBlock.SetFloat("_JumpGlow",color==TileColor.Yellow?JumpGlow:0);
            glowBlock.SetFloat("_EdgeBrightness",EdgeBrightness);
            glowBlock.SetFloat("_SpeedSpinStarted",SpeedSpinStarted);
            glowBlock.SetFloat("_RedFace",redFace);
            bool used=GreenConsumed;
            glowBlock.SetTexture("_LabelTex",cachedRenderer.sharedMaterial.GetTexture("_LabelTex") ?? Texture2D.blackTexture);
            glowBlock.SetFloat("_LabelOpacity",LabelOpacity*(used?Mathf.Lerp(.3f,1,TransitionBlend):1));
            glowBlock.SetFloat("_Consumed",used?1-TransitionBlend:0);
            glowBlock.SetColor("_BaseColor",tint);
            cachedRenderer.SetPropertyBlock(glowBlock);
            enabled=StepGlow>0 || JumpGlow>0 || FireBurst || transitioning;
        }
        public void SetColor(TileColor value)
        {
            if(value==TileColor.Orange)value=TileColor.Green;
            Revision++;GreenConsumed=false;IsStartingTile=false;firedAt=-100;jumpedAt=-100;
            color=value;ShowPreview(false,value);
        }
        // 예고는 표시 재질만 바꾼다. 실제 색과 접촉 이력은 유지한다.
        public void ShowPreview(bool preview,TileColor next)
        { ShowTransition(preview,next,preview?1:0); }
        public void ShowTransition(bool preview,TileColor next,float blend)
        {
            HasGravityPreview = false;
            preview &= IsFloor;
            transitionElapsed=preview?Mathf.Clamp(blend,0,3):0;
            transitioning=preview;
            DisplayColor=preview?next:color;
            TransitionBlend=preview?Mathf.SmoothStep(0,1,Mathf.Clamp01(blend)):0;
            LabelOpacity=preview?(blend<1?1-TransitionBlend:Mathf.SmoothStep(0,1,Mathf.Clamp01((blend-1)/2))):1;
            redFace=Mathf.Lerp(color==TileColor.Red?1:0,next==TileColor.Red?1:0,TransitionBlend);
            if(cachedRenderer==null) cachedRenderer=GetComponent<MeshRenderer>();
            if(palette!=null && palette.Length>=5)
            {
                cachedRenderer.sharedMaterial=palette[(int)(preview && blend>=1?next:color)];
                tint=UnityEngine.Color.Lerp(palette[(int)color].GetColor("_BaseColor"),palette[(int)next].GetColor("_BaseColor"),TransitionBlend);
            }
            if(IsNeutral)
            {
                tint=UnityEngine.Color.Lerp(UnityEngine.Color.black,palette[(int)next].GetColor("_BaseColor"),TransitionBlend);
                redFace=TransitionBlend*(next==TileColor.Red?1:0);
                if(!preview || blend<1) LabelOpacity=0;
            }
            LateUpdate();
        }
        internal void PlayContact(Vector3 up)
        {
            MarkStepped();
            if(color==TileColor.Blue)SpeedSpinStarted=Time.time;
            if(color==TileColor.Yellow)jumpedAt=Time.time;
            if(color==TileColor.Red || color==TileColor.Orange){firedAt=Time.time;FireNormal=up;}
            if(color==TileColor.Green || color==TileColor.Red)GreenConsumed=true;
            LateUpdate();
        }
    }
}
