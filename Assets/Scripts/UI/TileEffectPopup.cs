using TMPro;
using UnityEngine;

namespace NeonArcade
{
    public sealed class TileEffectPopup : MonoBehaviour
    {
        TMP_Text label;
        Transform view;
        Material neon;
        float age;
        bool penalty;
        Vector3 anchor;
        RectTransform destination;
        Vector2 flightStart;
        RectTransform flightLayer;

        internal static void ShowReward(Vector3 world, int reward, Color tint, RectTransform target, Camera camera)
        {
            var layer = (RectTransform)target.GetComponentInParent<Canvas>().transform;
            var rect = ArcadeMenu.Rect("Reward +" + reward,layer);
            var popup = rect.gameObject.AddComponent<TileEffectPopup>();
            popup.destination = target;
            popup.flightLayer = layer;
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.text = "+" + reward;
            text.fontSize = 40;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            rect.sizeDelta = new Vector2(140,54);
            popup.neon = ArcadeMenu.Neon(text,Color.Lerp(tint,Color.white,.25f));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer,camera.WorldToScreenPoint(world),null,out popup.flightStart);
            popup.flightStart.y = Mathf.Clamp(popup.flightStart.y,layer.rect.yMin+32,layer.rect.yMax-54);
            popup.flightStart.x = Mathf.Clamp(popup.flightStart.x,layer.rect.xMin+40,layer.rect.xMax-40);
            rect.localPosition = popup.flightStart;
        }
        public static TileEffectPopup ShowAt(Vector3 position,string words,Color color,Transform cameraTransform,TMP_FontAsset font=null,float sizeMultiplier=1,bool scorePenalty=false)
        {
            var go=new GameObject("Effect - "+words);
            var popup=go.AddComponent<TileEffectPopup>();
            popup.view=cameraTransform;go.transform.position=position;popup.anchor=position;
            popup.label=go.AddComponent<TextMeshPro>();
            popup.label.font=font!=null?font:TMP_Settings.defaultFontAsset;
            popup.label.text=words;popup.penalty=scorePenalty;
            popup.label.fontSize=5*sizeMultiplier;
            popup.label.alignment=TextAlignmentOptions.Center;
            popup.label.rectTransform.sizeDelta=new Vector2(4,1)*sizeMultiplier;
            popup.neon=new Material(popup.label.fontSharedMaterial);
            popup.neon.SetColor("_FaceColor",new Color(color.r*2.5f,color.g*2.5f,color.b*2.5f,1));
            popup.neon.EnableKeyword("UNDERLAY_ON");
            popup.neon.SetColor("_UnderlayColor",color);
            popup.neon.SetFloat("_UnderlayDilate",.4f);
            popup.neon.SetFloat("_UnderlaySoftness",.65f);
            popup.label.fontSharedMaterial=popup.neon;
            popup.Animate(0);
            return popup;
        }
        void Update()
        {
            age+=Time.deltaTime;
            if (destination != null)
            {
                float t = Mathf.Clamp01((age-.12f)/.90f);
                var end = (Vector2)flightLayer.InverseTransformPoint(destination.TransformPoint(destination.rect.center));
                float lift = Mathf.Min(90,flightLayer.rect.yMax-flightStart.y-24);
                transform.localPosition = Vector2.Lerp(flightStart,end,t) + Vector2.up*(4*t*(1-t)*lift);
                transform.localScale = Vector3.one*Mathf.Lerp(1,.60f,t);
                if(age>=1.10f) Destroy(gameObject);
                return;
            }
            Animate(age);
            if(age>=2.5f) Destroy(gameObject);
        }
        void Animate(float time)
        {
            if(view==null) return;
            transform.position=anchor+(view.position-anchor).normalized*1.6f;
            var facing=Quaternion.LookRotation(transform.position-view.position,view.up);
            if(penalty)
            {
                transform.rotation=facing;
                transform.localScale=Vector3.one*Mathf.Lerp(1,1.3f,Mathf.Clamp01(time/.6f));
                label.alpha=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((time-.6f)/.6f));
                if(time>=1.2f) Destroy(gameObject);
                return;
            }
            transform.rotation=facing*Quaternion.Euler(0,time<1?360*Mathf.SmoothStep(0,1,time):0,0);
            label.alpha=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((time-2)/.5f));
        }
        void OnDestroy() {if(neon!=null) Destroy(neon);}
    }
}
