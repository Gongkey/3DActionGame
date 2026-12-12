using UnityEngine;
using UnityEngine.UI;

namespace NeonArcade
{
    public sealed partial class PushRunning
    {
        AudioSource laserHum,spikeRumble,wallSound,magnetHum;
        AudioClip magnetPickup;
        AudioClip wallPulse;
        RawImage impact;
        Texture2D reticleTexture;
        void BuildReticle(RectTransform canvas)
        {
            const int size=64;
            reticleTexture=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float radius=new Vector2(x+.5f-size/2,y+.5f-size/2).magnitude;
                float edge=Mathf.Abs(radius-20);
                pixels[y*size+x]=new Color(.84f,.33f,1,Mathf.Exp(-edge*edge/8)+.32f*Mathf.Exp(-edge*edge/60));
            }
            reticleTexture.SetPixels32(pixels);reticleTexture.Apply(false,true);
            var rect=ArcadeMenu.Rect("Aim reticle",canvas);rect.sizeDelta=Vector2.one*35;
            impact=rect.gameObject.AddComponent<RawImage>();impact.texture=reticleTexture;impact.raycastTarget=false;impact.enabled=false;
        }
        float lastHit=-10;
        static readonly Color Mint=new Color(.55f,1,.9f);
        AudioSource SoundSource(string clip,bool loop)
        {
            var source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;source.loop=loop;source.clip=Resources.Load<AudioClip>("Audio/"+clip);
            return source;
        }
        void BuildPresentation()
        {
            ringProperties=new MaterialPropertyBlock();
            magnetPickup=Resources.Load<AudioClip>("Audio/PushMagnetPickup");
            magnetHum=SoundSource("PushMagnetField",true);
            laserHum=SoundSource("BeamLoop",true);laserHum.pitch=1.5f;
            spikeRumble=SoundSource("PushSpikeRumble",true);
            wallSound=SoundSource("PushWallPulse",false);wallPulse=wallSound.clip;
            var white=Mat("Magnet");white.SetColor("_Tint",Color.white*2);
            wallBumpRing=MakeRing("Number wall rebound",white);
            for(int i=0;i<ripples.Length;i++)ripples[i]=MakeRing("Impact ripple",white);
            laser=new GameObject("Gun beam").AddComponent<LineRenderer>();
            laser.transform.SetParent(transform,false);laser.positionCount=2;laser.widthMultiplier=.038f;
            laser.sharedMaterial=Mat("Magnet");laser.sharedMaterial.SetColor("_Tint",new Color(.12f,.7f,4));
            laser.enabled=false;
        }
        AudioSource wallBumpSound;
        LineRenderer wallBumpRing;
        Vector3 wallBumpPoint;
        float wallBumpAt=-10;
        Mesh routeMesh;
        Transform routeArrows;
        void BuildRouteArrows()
        {
            routeArrows=new GameObject("Countdown route arrows").transform;routeArrows.SetParent(transform,false);
            routeMesh=new Mesh{name="Forward arrow"};
            routeMesh.vertices=new[]{new Vector3(-.38f,0,-2),new Vector3(.38f,0,-2),new Vector3(.38f,0,.35f),
                new Vector3(1.25f,0,.35f),new Vector3(0,0,2.2f),new Vector3(-1.25f,0,.35f),new Vector3(-.38f,0,.35f)};
            routeMesh.triangles=new[]{0,2,1,0,6,2,5,4,3};routeMesh.RecalculateNormals();routeMesh.RecalculateBounds();
            var neon=Mat("Magnet");neon.SetColor("_Tint",new Color(1.1f,.015f,2f));
            neon.SetFloat("_Opacity",.85f);
            for(int flank=-1;flank<=1;flank+=2){
                var arrow=new GameObject("Route arrow").transform;arrow.SetParent(routeArrows,false);
                arrow.position=runner.position+Vector3.right*(flank*2.4f)-Vector3.up*.05f;
                arrow.gameObject.AddComponent<MeshFilter>().sharedMesh=routeMesh;
                arrow.gameObject.AddComponent<MeshRenderer>().sharedMaterial=neon;
            }
            routeArrows.gameObject.SetActive(false);
        }
        void ShowRouteArrows(bool visible)
        {
            routeArrows.gameObject.SetActive(visible);
            if(visible)routeArrows.localPosition=Vector3.forward*(.32f*Mathf.Sin((3-countdown)*Mathf.PI*2));
        }
        LineRenderer laser;
        readonly LineRenderer[] ripples=new LineRenderer[6];
        readonly float[] rippleTimes=new float[6];
        MaterialPropertyBlock ringProperties;
        int nextRipple;
        LineRenderer MakeRing(string name,Material mat)
        {
            var ring=new GameObject(name).AddComponent<LineRenderer>();
            ring.transform.SetParent(transform,false);ring.loop=true;ring.useWorldSpace=false;
            ring.sharedMaterial=mat;ring.widthMultiplier=.035f;ring.positionCount=48;
            for(int i=0;i<48;i++){float a=i*2*Mathf.PI/48;ring.SetPosition(i,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0));}
            ring.enabled=false;return ring;
        }
        void PlaceRing(LineRenderer ring,AimHit hit)
        {
            ring.enabled=true;ring.transform.SetPositionAndRotation(hit.point+hit.normal*.025f,Quaternion.LookRotation(hit.normal));
        }
        void AnimateRing(LineRenderer ring,float t,float min,float max)
        {
            ring.transform.localScale=Vector3.one*Mathf.Lerp(min,max,t);
            ringProperties.SetFloat("_Opacity",1-t);ring.SetPropertyBlock(ringProperties);
        }
        void WhiteRipple(AimHit hit)
        {
            PlaceRing(ripples[nextRipple],hit);rippleTimes[nextRipple]=elapsed;
            nextRipple=(nextRipple+1)%ripples.Length;
        }
        void DrawLaser(AimHit hit,bool firing)
        {
            var screen=view.WorldToScreenPoint(hit.point);
            impact.enabled=screen.z>0;
            if(impact.enabled){
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)impact.rectTransform.parent,screen,null,out var point);
                impact.rectTransform.anchoredPosition=point;
                impact.color=new Color(1,1,1,.88f+.12f*Mathf.Sin(elapsed*8));
            }
            laser.enabled=firing;laser.SetPosition(0,muzzle.position);laser.SetPosition(1,hit.point);
            for(int i=0;i<ripples.Length;i++){
                if(!ripples[i].enabled)continue;
                float t=(elapsed-rippleTimes[i])/.45f;
                if(t>=1)ripples[i].enabled=false;else AnimateRing(ripples[i],t,.12f,.85f);
            }
        }
        void UpdatePresentation(bool firing)
        {
            Shader.SetGlobalFloat("_RunnerSpikeGlow",1);Shader.SetGlobalFloat("_RunnerSpikeZ",rearZ);
            float rebound=(elapsed-wallBumpAt)/.38f;
            numberWallSkin.SetFloat("_Contact",1f-Mathf.SmoothStep(0f,1f,rebound));
            wallBumpRing.enabled=Playing && rebound<1;
            if(wallBumpRing.enabled){
                var point=wallBumpPoint;point.z=frontZ-.095f;
                wallBumpRing.transform.SetPositionAndRotation(point,Quaternion.LookRotation(Vector3.back));
                AnimateRing(wallBumpRing,rebound,.18f,2.1f);
            }
            float volume=GameMenuOptions.EffectsVolume;
            magnetHum.volume=volume*.65f;
            if(Playing && elapsed<magnetUntil){if(!magnetHum.isPlaying)magnetHum.Play();}
            else if(magnetHum.isPlaying)magnetHum.Stop();
            laserHum.volume=.03f*volume;wallSound.volume=.8f*volume;
            if(firing && Playing){if(!laserHum.isPlaying)laserHum.Play();}
            else laserHum.Stop();
            float proximity=Mathf.Clamp01(1-(runner.position.z-rearZ)/(15*TileSize));
            spikeRumble.volume=.8f*volume*proximity;
            if(Playing && proximity>0){if(!spikeRumble.isPlaying)spikeRumble.Play();}
            else spikeRumble.Stop();
            float flash=Mathf.Clamp01(1-(elapsed-lastHit)/.16f);
            hudEnergy.color=Color.Lerp(Mint,new Color(1,.23f,.2f),flash*.8f);
            hudEnergy.fontSharedMaterial.SetColor("_UnderlayColor",hudEnergy.color);
            hudEnergy.transform.localScale=Vector3.one*(1+.10f*flash*(.4f+.6f*Mathf.Abs(Mathf.Cos(elapsed*58))));
        }
        void StopPresentation(){wallBumpRing.enabled=false;magnetHum.Stop();laserHum.Stop();spikeRumble.Stop();wallSound.Stop();impact.enabled=false;laser.enabled=false;foreach(var ring in ripples)ring.enabled=false;beamTarget=null;beamPower=1;shotTime=0;}
    }
}
