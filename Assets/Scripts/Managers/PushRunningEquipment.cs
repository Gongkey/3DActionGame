using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NeonArcade
{
    public sealed partial class PushRunning
    {
        Transform gun,muzzle;
        Material demonText,padSkin;
        void BuildRayGun()
        {
            gun=new GameObject("Ray gun").transform;
            gun.SetParent(view.transform,false);
            gun.localPosition=new Vector3(.32f,-.16f,.51f);
            gun.localScale=Vector3.one*.47f;
            var metal=Mat("Magnet");metal.SetColor("_Tint",new Color(.1f,.18f,.23f));metal.SetFloat("_RimGlow",1.3f);
            var light=Mat("Magnet");light.SetColor("_Tint",new Color(.5f,1.6f,2));
            metal.SetFloat("_Opacity",.8f);light.SetFloat("_Opacity",.8f);
            Shape("Receiver",PrimitiveType.Cube,gun,metal,Vector3.zero,new Vector3(.15f,.13f,.32f));
            Shape("Grip",PrimitiveType.Cube,gun,metal,new Vector3(0,-.09f,-.05f),new Vector3(.09f,.19f,.1f)).localRotation=Quaternion.Euler(-18,0,0);
            var barrel=Shape("Emitter barrel",PrimitiveType.Cylinder,gun,metal,new Vector3(0,.018f,.20f),new Vector3(.10f,.13f,.10f));
            barrel.localRotation=Quaternion.Euler(90,0,0);
            muzzle=Shape("Emitter",PrimitiveType.Sphere,gun,light,new Vector3(0,.018f,.335f),new Vector3(.065f,.065f,.02f));
            gun.gameObject.SetActive(false);
        }

        IEnumerator FadeCollected(Transform item,float duration)
        {
            var faces=new List<(Renderer renderer,int index,MaterialPropertyBlock block,float opacity,Color color,bool custom)>();
            foreach(var renderer in item.GetComponentsInChildren<Renderer>()){
                var slots=renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++){
                    var mat=slots[i];bool custom=mat.HasProperty("_Opacity");
                    if(!custom && !mat.HasProperty("_BaseColor"))continue;
                    var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block,i);
                    faces.Add((renderer,i,block,custom?mat.GetFloat("_Opacity"):1,custom?Color.white:mat.GetColor("_BaseColor"),custom));
                }
            }
            for(float age=0;age<duration;){
                if(running || ended)age+=Time.deltaTime;
                float remaining=1-Mathf.Clamp01(age/duration);
                foreach(var face in faces){
                    if(face.custom)face.block.SetFloat("_Opacity",face.opacity*remaining);
                    else {var color=face.color;color.a*=remaining;face.block.SetColor("_BaseColor",color);}
                    face.renderer.SetPropertyBlock(face.block,face.index);
                }
                yield return null;
            }
            Destroy(item.gameObject);
        }

        const float PadThickness=.32f;
        enum PadMotion { Hover, Drift, Fixed }
        sealed class AirPad {
            public Transform body;
            public Renderer renderer;
            public PadMotion motion;
            public int row,greenColumn=-1;
            public float thickness=PadThickness;
            public float speed,phase,lane,previousLane,z,size=TileSize*.5f,top,previousTop;
        }
        readonly List<AirPad> airPads=new List<AirPad>();
        readonly List<int> greenLanes=new List<int>();
        AirPad standingPad;
        int padFloor=-1,padEnd;
        readonly AirPad[] raisedGreens=new AirPad[Rows];
        void UpdateAirPads(float dt)
        {
            if(!padSkin)padSkin=Mat("RunnerSpeedPad");
            bool rotated=padFloor!=floor;
            for(int i=airPads.Count-1;i>=0;i--){
                var pad=airPads[i];
                bool changedGreen=pad.greenColumn>=0 && raisedGreenColumn[pad.row]!=pad.greenColumn;
                if(!rotated && !changedGreen && pad.row>=firstRow && pad.z>rearZ)continue;
                if(pad.greenColumn>=0)raisedGreens[pad.row]=null;
                if(standingPad==pad)standingPad=null;
                Destroy(pad.body.gameObject);airPads.RemoveAt(i);
            }
            if(rotated){padFloor=floor;padEnd=firstRow;}
            for(int row=Mathf.Max(FirstPlayableRow,padEnd);row<Mathf.Min(lastRow,Rows-1);row++){
                if(!IsPadRow(row))continue;
                greenLanes.Clear();
                for(int x=0;x<FloorWidth;x++)
                    if(floorKinds[row,x]==1 && Mathf.Abs(Lane(x)+rowOffsets[row])<=LaneLimit)
                        greenLanes.Add(x);
                for(int i=0;i<3 && greenLanes.Count>0;i++){
                    int pick=Random.Range(0,greenLanes.Count);
                    float lane=Lane(greenLanes[pick])+rowOffsets[row];greenLanes.RemoveAt(pick);
                    var body=Shape("Floating speed tile",PrimitiveType.Cube,transform,padSkin,Vector3.zero,new Vector3(TileSize,PadThickness,TileSize));
                    body.rotation=Quaternion.LookRotation(Vector3.forward,Inward[floor]);
                    airPads.Add(new AirPad{body=body,renderer=body.GetComponent<Renderer>(),motion=(PadMotion)Random.Range(0,3),
                        lane=lane,z=(row+.5f)*TileSize,row=row,phase=Random.value*2*Mathf.PI,speed=Random.value<.5f?-TileSize:TileSize});
                }
            }
            padEnd=lastRow;
            if(difficulty==Difficulty.Hard){
                for(int row=Mathf.Max(FirstPlayableRow,firstRow);row<Mathf.Min(lastRow,Rows-1);row++){
                    int x=raisedGreenColumn[row];float z=(row+.5f)*TileSize;
                    if(x<0 || raisedGreens[row]!=null || floorKinds[row,x]!=1 || z<=rearZ)continue;
                    bool floating=Random.value<.5f;
                    float thickness=floating?TileSize:TileSize*Random.Range(1.2f,1.8f);
                    var body=Shape("Raised green tile",PrimitiveType.Cube,transform,raisedGreenSkin,Vector3.zero,new Vector3(TileSize,thickness,TileSize));
                    body.rotation=Quaternion.LookRotation(Vector3.forward,Inward[floor]);
                    var p=new AirPad{body=body,renderer=body.GetComponent<Renderer>(),row=row,z=z,greenColumn=x,
                        lane=Lane(x)+rowOffsets[row],thickness=thickness,phase=floating?TileSize*1.5f:0};
                    airPads.Add(p);raisedGreens[row]=p;
                }
            }
            foreach(var pad in airPads)MovePad(pad,dt);
        }
        void MovePad(AirPad p,float dt)
        {
            p.previousLane=p.lane;
            float height=.05f+PadThickness*.5f;
            var up=Inward[floor];var right=Right(up);
            if(p.greenColumn>=0){
                p.lane=Lane(p.greenColumn)+rowOffsets[p.row];
                height=p.phase+p.thickness*.5f;
                p.renderer.enabled=Mathf.Abs(p.lane)<Half+TileSize*.5f;
            }else if(p.motion==PadMotion.Hover){
                p.phase+=Mathf.PI*dt;
                height+=1.4f*(1-Mathf.Cos(p.phase));
            }
            if(p.motion==PadMotion.Drift){
                float low=-LaneLimit,high=LaneLimit;
                var center=Cell(floor,p.lane,p.z)+up*height;
                foreach(var demon in demons.Values){
                    var b=demon.bounds;var delta=center-b.center;
                    if(Mathf.Abs(delta.z)>=b.extents.z+p.size-.001f ||
                       Mathf.Abs(Vector3.Dot(delta,up))>=Mathf.Abs(Vector3.Dot(b.extents,up))+PadThickness*.5f)continue;
                    float obstacle=Vector3.Dot(b.center,right);
                    float separation=Mathf.Abs(Vector3.Dot(b.extents,right))+p.size;
                    if(obstacle<p.lane)low=Mathf.Max(low,obstacle+separation);
                    else high=Mathf.Min(high,obstacle-separation);
                }
                if(high>low){
                    float span=high-low;
                    float travel=Mathf.Clamp(p.lane,low,high)-low+p.speed*dt;
                    p.lane=low+Mathf.PingPong(travel,span);
                    if(Mathf.Repeat(travel,2*span)>=span)p.speed=-p.speed;
                }
            }
            p.previousTop=p.top>0?p.top:height+p.thickness*.5f;p.top=height+p.thickness*.5f;
            p.body.position=Cell(floor,p.lane,p.z)+up*height;
        }
        void BlockPadSides(Vector3 previous,ref Vector3 pos)
        {
            var up=Inward[floor];var right=Right(up);
            const float skin=.001f;
            float time=0;
            // Sweep against the moving pad in its own coordinate frame, then slide along the first face hit.
            for(int pass=0;pass<4;pass++){
                float first=2,penetration=0;Vector3 normal=default,padTravel=default;
                foreach(var pad in airPads){
                    if(!pad.renderer.enabled)continue;
                    var travel=right*(pad.lane-pad.previousLane)+up*(pad.top-pad.previousTop);
                    var delta=previous-pad.body.position+travel*(1-time);
                    var step=pos-previous-travel*(1-time);
                    var start=new Vector3(Vector3.Dot(delta,right),Vector3.Dot(delta,up),delta.z);
                    var motion=new Vector3(Vector3.Dot(step,right),Vector3.Dot(step,up),step.z);
                    var extent=new Vector3(pad.size+.275f,pad.thickness*.5f+.55f,pad.size+.275f);
                    if(!SweepPad(start,motion,extent,out float t,out var face,out float depth) || t>=first)continue;
                    first=t;penetration=depth;normal=right*face.x+up*face.y+Vector3.forward*face.z;padTravel=travel;
                }
                if(first>1)break;
                previous=Vector3.Lerp(previous,pos,first)+normal*(penetration+skin);
                time+=first*(1-time);
                float inward=Vector3.Dot(pos-previous-padTravel*(1-time),normal);
                if(inward<0)pos-=normal*inward;
                float speed=Vector3.Dot(velocity,normal);
                if(speed<0)velocity-=normal*speed;
            }
        }
        static bool SweepPad(Vector3 start,Vector3 motion,Vector3 extent,out float time,out Vector3 face,out float depth)
        {
            time=0;face=Vector3.zero;depth=0;
            float entry=float.NegativeInfinity,exit=1,minDepth=float.PositiveInfinity;
            int entryAxis=0,nearAxis=0;
            for(int axis=0;axis<3;axis++){
                float a=start[axis],d=motion[axis],r=extent[axis];
                float gap=r-Mathf.Abs(a);
                if(gap<minDepth){minDepth=gap;nearAxis=axis;}
                if(Mathf.Abs(d)<.000001f){if(gap<0)return false;continue;}
                float t1=(-r-a)/d,t2=(r-a)/d,near=Mathf.Min(t1,t2);
                if(near>entry){entry=near;entryAxis=axis;}
                exit=Mathf.Min(exit,Mathf.Max(t1,t2));
            }
            if(minDepth>=0){
                face[nearAxis]=Mathf.Sign(start[nearAxis]);
                depth=minDepth;
                return depth>.00001f || Vector3.Dot(motion,face)<0;
            }
            if(entry<0 || entry>exit || entry>1)return false;
            time=entry;face[entryAxis]=-Mathf.Sign(motion[entryAxis]);return true;
        }
        void LandOnPad(Vector3 previous,ref Vector3 pos)
        {
            var up=Inward[floor];var old=standingPad;standingPad=null;
            if(Vector3.Dot(velocity,up)>0)return;
            float before=Vector3.Dot(previous,up)+Half-.55f,after=Vector3.Dot(pos,up)+Half-.55f;
            foreach(var p in airPads){
                if(!p.renderer.enabled || Mathf.Abs(pos.z-p.z)>p.size+.275f || Mathf.Abs(Vector3.Dot(pos,Right(up))-p.lane)>p.size+.275f)continue;
                if(before<p.previousTop-.06f || after>p.top+.06f && old!=p)continue;
                pos+=up*(p.top-after);velocity=Vector3.ProjectOnPlane(velocity,up);standingPad=p;
                if(old!=p && p.greenColumn<0){
                    speedUntil=elapsed+1.2f;
                    PlayerVisualEffects.PulseAt(pos-up*.54f,up);
                    TileEffectPopup.ShowAt(pos,words[4],Color.cyan,view.transform);
                    tileAndPickupSound.PlayOneShot(effects["Blue"]);
                }
                break;
            }
        }
    }
}
