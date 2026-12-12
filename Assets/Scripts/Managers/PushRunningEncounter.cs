using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NeonArcade
{
    public sealed partial class PushRunning
    {
        sealed class Pickup
        {
            public Transform body;
            public int kind,row;
            public float lane,z,speed,phase;
            public Vector2 drift;
            public Vector3 transferStart;
            public float airborne,vertical,kickUntil; public int lastPad=-1;
            public bool transferring,attracted;
        }
        enum DemonHeight { Fixed, Rising, Floating, Low }
        sealed class Demon
        {
            public Transform cube;
            public Bounds bounds;
            public Vector2Int cell;
            public TextMeshPro label;
            public DemonHeight profile;
            public Vector3 basePoint,up;public int row;
            public float phase;
            public int hp;
            public float contactEnd,pulseStart=-1,pulseEnd=-1,visualScale=1;
            public Renderer renderer;
        }
        readonly Dictionary<Vector2Int,Demon> demons=new Dictionary<Vector2Int,Demon>();
        readonly bool[] rowSpawned=new bool[Rows];
        Material demonSkin,whiteLight,bombShell,bombTrim;
        AudioClip blockBreak,spikeSound;
        ParticleSystem spikeAura;
        float floorChangedAt=-1;
        float lastWallHit=-1;
        int WallPoints=>Mathf.CeilToInt(Mathf.Max(0,(Finish-frontZ)*10/TileSize-.0001f));
        MaterialPropertyBlock contactProperties;
        void BuildSpikeAura()
        {
            var go=new GameObject("Spike warning droplets");
            go.transform.SetParent(rear,false);
            spikeAura=go.AddComponent<ParticleSystem>();spikeAura.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=spikeAura.main;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.maxParticles=150;main.startLifetime=1.25f;main.startSpeed=0;main.startSize=new ParticleSystem.MinMaxCurve(.22f,.48f);
            main.startColor=new Color(1,.025f,.04f,.7f);
            var shape=spikeAura.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(2*Half,2*Half,.02f);
            var motion=spikeAura.velocityOverLifetime;motion.enabled=true;motion.space=ParticleSystemSimulationSpace.Local;
            motion.z=5*TileSize/1.25f;
            var emission=spikeAura.emission;emission.rateOverTime=60;
            var sizes=spikeAura.sizeOverLifetime;sizes.enabled=true;sizes.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
            var r=go.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Stretch;r.lengthScale=2.1f;r.velocityScale=.02f;
            r.sharedMaterial=Mat("SpikeDroplet");
        }
        LineRenderer magnetRing,bombRing;
        const float BombRadius=10*TileSize;
        static readonly Color BombRim=new Color(1f,.83f,.015f);
        const int DemonBeamDamage=10;
        const float MagnetRadius=TileSize*3.15f;
        float flightTime=-1;
        int flightTiles;
        Vector3 flightStart,flightUp;
        void BuildEncounter()
        {
            contactProperties=new MaterialPropertyBlock();
            blastClip=Resources.Load<AudioClip>("Audio/BombBlast");
            blockBreak=Resources.Load<AudioClip>("Audio/BlockBreak");spikeSound=Resources.Load<AudioClip>("Audio/SpikePierce");BuildSpikeAura();
            demonSkin=Mat("PushWall");demonSkin.SetFloat("_Spikes",2);demonSkin.SetFloat("_DepthWrite",0);demonSkin.renderQueue=3000;
            demonSkin.SetFloat("_DepthBias",-4);
            whiteLight=Mat("Magnet");whiteLight.SetColor("_Tint",Color.white*4);
            bombShell=Mat("PlayerAura");bombShell.SetColor("_BeamTint",BombRim);
            bombTrim=Mat("Magnet");bombTrim.SetColor("_Tint",new Color(.014f,.013f,.01f));
            magnetRing=new GameObject("Magnetic field").AddComponent<LineRenderer>();
            magnetRing.transform.SetParent(transform,false);magnetRing.sharedMaterial=whiteLight;
            magnetRing.widthMultiplier=.045f;magnetRing.useWorldSpace=false;magnetRing.loop=true;
            magnetRing.positionCount=96;
            for(int i=0;i<96;i++){
                float a=i*2*Mathf.PI/96;
                magnetRing.SetPosition(i,new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*MagnetRadius);
            }
            magnetRing.enabled=false;
            bombRing=Instantiate(magnetRing,transform);bombRing.name="Bomb range";
            bombRing.sharedMaterial=Mat("PushBombRange");bombRing.widthMultiplier=.10f;
            for(int i=0;i<bombRing.positionCount;i++)bombRing.SetPosition(i,magnetRing.GetPosition(i)*(BombRadius/MagnetRadius));
        }
        void UpdateRow(int row,int next,bool visible,bool repaint)
        {
            if(row==Rows-1 || row<FirstPlayableRow)return;
            for(int i=pickups.Count-1;i>=0;i--){
                var item=pickups[i];
                if(item.row==row && !MagnetPulls(item) && ((!visible && item.kind!=2) || (repaint && item.kind==0)))RemovePickup(i);
            }
            for(int x=0;x<FloorWidth;x++){
                var key=new Vector2Int(x,row);
                if(demons.TryGetValue(key,out var old)){Destroy(old.cube.gameObject);demons.Remove(key);}
            }
            if(!visible || rowSpawned[row])return;
            rowSpawned[row]=true;
            SpawnScheduled(1,3);
            SpawnScheduled(2,15);
            SpawnScheduled(3,30);
            void SpawnScheduled(int kind,int interval){
                int count=ScheduledCopies(row,interval);
                for(int i=0;i<count;i++)SpawnItem(kind,row,Random.Range(0,Width),next);
            }
        }
        void SpawnItem(int kind,int row,int x,int face=-1)
        {
            var item=new Pickup{kind=kind,row=row,lane=kind==0?Mathf.Clamp(Lane(x)+rowOffsets[row],-LaneLimit,LaneLimit):(x+.5f)*TileSize-Half,z=(row+.5f)*TileSize,
                speed=Random.Range(1.1f,2.4f),phase=Random.value*360,drift=Random.insideUnitCircle.normalized};
            var go=new GameObject(kind==0?"Diamond":kind==1?"Row star":kind==2?"Roaming magnet":"Shockwave bomb");item.body=go.transform;
            go.transform.SetParent(transform,false);go.transform.localScale=Vector3.one*(kind==0?1.386f:kind==1?1.65f:kind==3?1f:1.1f);
            if(kind==3)DestroyBlocksBombPickup.BuildModel(go.transform,TileSize*.75f,bombShell,bombTrim);
            else {
            go.AddComponent<MeshFilter>().sharedMesh=kind==2?magnet:PickupShape.Shared(kind==1);
            var r=go.AddComponent<MeshRenderer>();if(kind==2){
                r.sharedMaterials=new[]{gems[2],gems[3]};
                Shape("White rim",PrimitiveType.Sphere,go.transform,magnetShell,Vector3.zero,Vector3.one*1.48f);
            }else r.sharedMaterial=gems[kind];
            }
            int side=face<0?floor:face;
            item.body.position=Cell(side,item.lane,item.z)+Inward[side]*(kind==1?.875f:kind==3?.8f:.55f);
            pickups.Add(item);
        }
        void RemovePickup(int i){Destroy(pickups[i].body.gameObject);pickups.RemoveAt(i);}
        void UpdateStarGlow()
        {
            float pulse=2.4f+.35f*Mathf.Sin(elapsed*4.5f);
            gems[1].SetFloat("_RimGlow",pulse);
        }
        bool MagnetPulls(Pickup item)=>elapsed<magnetUntil && (item.attracted ||
            Vector3.ProjectOnPlane(item.body.position-runner.position,gravity.Up).sqrMagnitude<=MagnetRadius*MagnetRadius);
        void MoveItems(float dt)
        {
            UpdateStarGlow();
            for(int i=pickups.Count-1;i>=0;i--){
                var p=pickups[i];
                Vector3 target;
                if(MagnetPulls(p)){
                    p.attracted=true;
                    target=Vector3.MoveTowards(p.body.position,runner.position,30*dt);
                    p.z=target.z;p.lane=Vector3.Dot(target,Right(Inward[floor]));
                    p.airborne=Mathf.Max(0,Vector3.Dot(target,Inward[floor])+Half-.55f);
                    p.vertical=0;p.kickUntil=0;p.transferring=false;
                }else{
                    p.attracted=false;
                    if(p.kind==1){
                        p.lane+=p.speed*dt;
                        if(p.lane>=LaneLimit){p.lane=2*LaneLimit-p.lane;p.speed=-Mathf.Abs(p.speed);}
                        else if(p.lane<=-LaneLimit){p.lane=-2*LaneLimit-p.lane;p.speed=Mathf.Abs(p.speed);}
                    }
                    if(p.kind==2 || p.kind==0){
                        p.drift=(Quaternion.Euler(0,0,Mathf.Sin(elapsed+p.phase)*55*dt)*p.drift).normalized;
                        if(Mathf.Abs(p.lane)>=LaneLimit && p.drift.x*p.lane>0)p.drift.x=-p.drift.x;
                        if(p.z>=frontZ-.6f && p.drift.y>0)p.drift.y=-p.drift.y;
                        p.lane=Mathf.Clamp(p.lane+p.drift.x*p.speed*dt,-LaneLimit,LaneLimit);p.z+=p.drift.y*p.speed*dt;
                    }
                    if(p.z<rearZ+.65f){RemovePickup(i);continue;}
                    bool transfer=gravity.IsWarning;
                    int side=transfer?(int)gravity.PlannedDirection:floor;
                    target=Cell(side,p.lane,Mathf.Min(p.z,frontZ-.25f))+Inward[side]*(p.kind==1?.875f:p.kind==0?.82f:p.kind==3?.8f:.55f);
                    if(transfer){
                        if(!p.transferring){p.transferStart=p.body.position;p.transferring=true;}
                        target=Vector3.Lerp(p.transferStart,target,Mathf.SmoothStep(0,1,gravity.TransitionProgress));
                    }else p.transferring=false;
                    int rz=Mathf.Clamp(Mathf.FloorToInt(p.z/TileSize),0,Rows-1);
                    int col=FloorIndex(p.lane,rz),pad=rz*FloorWidth+col;
                    if(p.airborne<=0 && exposed[rz] && floorKinds[rz,col]==3 && p.lastPad!=pad){
                        p.lastPad=pad;p.vertical=ItemLaunchSpeed;
                    }
                    if(pad!=p.lastPad)p.lastPad=-1;
                    p.vertical-=gravity.normal*JumpGravityMultiplier*dt;p.airborne=Mathf.Max(0,p.airborne+p.vertical*dt);
                    if(p.airborne==0)p.vertical=0;
                    target+=gravity.Up*p.airborne;
                    if(elapsed<p.kickUntil){p.z-=TileSize*5*dt/.9f;target.z=p.z;}
                    else if(TouchesDemon(p.body.position,target,Vector3.one*.35f,out _)){
                        p.kickUntil=elapsed+.9f;p.vertical=ItemLaunchSpeed;
                    }
                }
                p.body.position=target;p.body.rotation=Quaternion.LookRotation(Vector3.forward,gravity.Up)*Quaternion.Euler(0,p.phase+elapsed*80,0);
                if(Vector3.Distance(target,runner.position)>(p.kind==1?1.055f:p.kind==0 || p.kind==3?1f:.78f))continue;
                if(p.kind==3){TileEffectPopup.ShowAt(target,"Bomb +1",BombRim,view.transform);SetBombCount(bombs+1);}
                else if(p.kind==2){
                    TileEffectPopup.ShowAt(target,"Magnet",Color.white,view.transform);
                    magnetUntil=elapsed+3;
                    tileAndPickupSound.PlayOneShot(magnetPickup);
                }
                else {
                    bool star=p.kind==1;
                    int reward=star?10:3;
                    energy+=reward;
                    tileAndPickupSound.PlayOneShot(effects[star?"Star":"Diamond"]);
                    TileEffectPopup.ShowAt(target,"+"+reward,star?new Color(1,.7f,.1f):new Color(.1f,1,.65f),view.transform);
                }
                RemovePickup(i);
            }
        }
        void SpawnDemon(Vector2Int cell)
        {
            var up=Inward[floor];
            var pos=Cell(floor,Lane(cell.x),(cell.y+.5f)*TileSize)+up*(TileSize*.5f);
            var cube=new GameObject("Demon block").transform;cube.SetParent(transform,false);
            var body=Shape("Shell",PrimitiveType.Cube,cube,demonSkin,Vector3.zero,Vector3.one*TileSize);
            var label=new GameObject("Demon health").AddComponent<TextMeshPro>();label.transform.SetParent(cube,false);
            label.fontSize=7.2f;label.fontStyle=FontStyles.Bold;label.alignment=TextAlignmentOptions.Center;
            if(!demonText){demonText=ArcadeMenu.Neon(label,Color.red);demonText.SetColor("_FaceColor",new Color(2.6f,1,1));materials.Add(demonText);}
            label.fontSharedMaterial=demonText;label.color=new Color(1,.085f,.065f);label.rectTransform.sizeDelta=new Vector2(1.8f,.8f);
            int hp=difficulty==Difficulty.Hard?10*Random.Range(1,4):10;label.text=hp.ToString();
            demons[cell]=new Demon{cell=cell,cube=cube,renderer=body.GetComponent<Renderer>(),basePoint=pos-up*(TileSize*.5f),row=cell.y,up=up,profile=(DemonHeight)Random.Range(0,4),phase=Random.value*2*Mathf.PI,hp=hp,label=label,bounds=new Bounds(pos,Vector3.one*TileSize)};
        }
        void UpdateDemonHeights()
        {
            foreach(var demon in demons.Values){
                float height=TileSize;
                if(demon.profile==DemonHeight.Low)height=TileSize*.25f;
                if(demon.profile==DemonHeight.Rising)height=TileSize*(1+.8f*Mathf.Sin(elapsed*2+demon.phase));
                float lift=demon.profile==DemonHeight.Floating?TileSize*1.5f:0;
                var thickness=Vector3.Scale(demon.up,demon.up);
                var size=Vector3.one*TileSize+thickness*(height-TileSize);
                var center=demon.basePoint+Right(demon.up)*rowOffsets[demon.row]+demon.up*(lift+height*.5f);
                demon.cube.position=center;demon.renderer.transform.rotation=Quaternion.LookRotation(Vector3.forward,demon.up);demon.renderer.transform.localScale=new Vector3(TileSize,height,TileSize);
                demon.bounds=new Bounds(center,size);
            }
        }
        Demon beamTarget;
        int beamPower=1;
        struct AimHit {
            public Vector3 point,normal;
            public Demon demon;
            public Vector2Int key;
            public bool numberWall;
        }
        AimHit TraceBeam()
        {
            var ray=new Ray(muzzle.position,muzzle.forward);
            float end=float.PositiveInfinity;
            var result=new AimHit();
            for(int axis=0;axis<3;axis++){
                float d=ray.direction[axis];if(Mathf.Abs(d)<.00001f)continue;
                float edge=axis==2?(d>0?frontZ:rearZ):Mathf.Sign(d)*Half;
                float t=Mathf.Max(0,(edge-ray.origin[axis])/d);
                if(t>=end)continue;
                end=t;result.normal=Vector3.zero;result.normal[axis]=-Mathf.Sign(d);
                result.numberWall=axis==2 && d>0;
            }
            foreach(var pair in demons){
                if(!IntersectSurface(ray,pair.Value.bounds,ref end,out var normal))continue;
                result.demon=pair.Value;result.key=pair.Key;result.normal=normal;result.numberWall=false;
            }
            foreach(var pad in airPads){
                if(!pad.renderer.enabled)continue;
                if(!IntersectSurface(ray,pad.renderer.bounds,ref end,out var normal))continue;
                result.demon=null;result.normal=normal;result.numberWall=false;
            }
            result.point=ray.GetPoint(end);return result;
        }
        static bool IntersectSurface(Ray ray,Bounds bounds,ref float end,out Vector3 normal)
        {
            normal=Vector3.zero;
            if(bounds.Contains(ray.origin)){normal=-ray.direction;end=0;return true;}
            if(!bounds.IntersectRay(ray,out float t) || t<0 || t>end)return false;
            end=t;var delta=ray.GetPoint(t)-bounds.center;
            int face=0;float gap=float.PositiveInfinity;
            for(int i=0;i<3;i++){
                float dist=Mathf.Abs(Mathf.Abs(delta[i])-bounds.extents[i]);
                if(dist<gap){gap=dist;face=i;}
            }
            normal[face]=Mathf.Sign(delta[face]);return true;
        }
        bool FireLaser(float dt)
        {
            var aim=TraceBeam();
            bool held=PlayBindings.Read(PlayAction.RunFire);
            bool firing=held && energy>=(aim.demon!=null && difficulty==Difficulty.Hard?DemonBeamDamage:1);
            if(!held){beamPower=1;shotTime=0;}
            if(held && !firing)shotTime=Mathf.Max(0,shotTime-dt);
            if(firing){
                shotTime-=dt;
                while(shotTime<=0 && energy>=(aim.demon!=null && difficulty==Difficulty.Hard?DemonBeamDamage:1)){
                    int damage=Mathf.Min(energy,aim.demon!=null?DemonBeamDamage:beamPower);
                    energy-=aim.demon!=null || aim.numberWall?damage:1;lastHit=elapsed;beamPower+=2;shotTime+=.1f;
                    if(aim.demon!=null){
                        var hit=aim.demon;hit.hp-=damage;
                        if(hit.hp<=0){BreakDemon(aim.key,hit,true);aim=TraceBeam();}
                        else {
                            hit.label.SetText("{0}",hit.hp);
                            if(elapsed>=hit.pulseEnd)hit.pulseStart=elapsed;
                            hit.pulseEnd=elapsed+.4f;
                        }
                    }else{
                        WhiteRipple(aim);
                        if(aim.numberWall)lastWallHit=elapsed;
                        if(aim.numberWall && frontZ<Finish){
                            frontZ=Mathf.Min(Finish,frontZ+damage*(TileSize/10f));
                            wallSound.PlayOneShot(wallPulse);aim=TraceBeam();
                        }
                    }
                }
            }
            beamTarget=firing?aim.demon:null;
            DrawLaser(aim,firing);
            return firing;
        }
        void BreakDemon(Vector2Int key,Demon hit,bool sound,float flashDuration=0)
        {
                demons.Remove(key);floorKinds[key.y,key.x]=0;
                Blacken(surfaces[floor,key.y,key.x]);
                if(sound)tileAndPickupSound.PlayOneShot(blockBreak);
                StartCoroutine(Shatter(hit.cube.position));Destroy(hit.cube.gameObject,flashDuration);
        }
        readonly List<Vector2Int> bombKills=new List<Vector2Int>();
        int bombs;
        TMP_Text bombCountLabel,bombHint;
        Material bombSmoke;
        AudioClip blastClip;
        void UseBomb()
        {
            if(bombs<=0)return;
            SetBombCount(bombs-1);
            Vector3 center=runner.position;
            const float radius=BombRadius;
            tileAndPickupSound.PlayOneShot(blastClip);
            BlastTiles(center,radius);
            bombKills.Clear();
            foreach(var entry in demons){
                var hit=entry.Value;
                if(hit.bounds.SqrDistance(center)>radius*radius)continue;
                if(difficulty==Difficulty.Hard){
                    hit.hp-=10;
                    if(hit.hp>0){
                        hit.label.SetText("{0}",hit.hp);
                        hit.pulseStart=elapsed;hit.pulseEnd=elapsed+.4f;
                        continue;
                    }
                }
                bombKills.Add(entry.Key);
            }
            for(int i=0;i<bombKills.Count;i++)BreakDemon(bombKills[i],demons[bombKills[i]],i==0);
            for(int i=pickups.Count-1;i>=0;i--){
                var item=pickups[i];
                if((item.body.position-center).sqrMagnitude>radius*radius)continue;
                pickups.RemoveAt(i);StartCoroutine(FadeCollected(item.body,1f));
            }
            StartCoroutine(ParticleBurst(center,radius));
        }
        static void DisableTileEffect(Renderer surface)
        {
            if(surface.TryGetComponent<TileController>(out var tile))tile.enabled=false;
            surface.SetPropertyBlock(null);
        }
        void Blacken(Renderer surface,bool wall=false)
        {
            DisableTileEffect(surface);surface.sharedMaterial=wall?wallTileSkin:tiles[0];
        }
        void BlastTiles(Vector3 center,float radius)
        {
            float squared=radius*radius;
            int start=Mathf.Max(firstRow,Mathf.FloorToInt((center.z-radius)/TileSize));
            int end=Mathf.Min(lastRow,Mathf.FloorToInt((center.z+radius)/TileSize)+1);
            var green=new List<Vector3>();var yellow=new List<Vector3>();
            var futureGreen=new List<Vector3>();var futureYellow=new List<Vector3>();
            for(int z=start;z<end;z++)for(int side=0;side<4;side++)for(int x=0;x<FloorWidth;x++){
                var surface=surfaces[side,z,x];
                if(blastedTiles[side,z,x] || surface.bounds.SqrDistance(center)>squared)continue;
                blastedTiles[side,z,x]=true;
                if(side==floor){
                    int kind=floorKinds[z,x];floorKinds[z,x]=0;
                    if(surface.gameObject.activeSelf && (kind==1 || kind==3))
                        (kind==1?green:yellow).Add(surface.transform.position);
                }
                if(side==previewFace){
                    int kind=plannedKinds[z,x];plannedKinds[z,x]=0;
                    if(surface.gameObject.activeSelf && (kind==1 || kind==3))
                        (kind==1?futureGreen:futureYellow).Add(surface.transform.position);
                }
                Blacken(surface,side!=floor);
            }
            EmitTileChips(green,Inward[floor],1);EmitTileChips(yellow,Inward[floor],3);
            if(previewFace>=0){
                EmitTileChips(futureGreen,Inward[previewFace],1);EmitTileChips(futureYellow,Inward[previewFace],3);
            }
            for(int i=airPads.Count-1;i>=0;i--){
                var pad=airPads[i];if(pad.renderer.bounds.SqrDistance(center)>squared)continue;
                if(pad.greenColumn>=0){raisedGreens[pad.row]=null;raisedGreenColumn[pad.row]=-1;}
                if(standingPad==pad)standingPad=null;
                Destroy(pad.body.gameObject);airPads.RemoveAt(i);
            }
        }
        void EmitTileChips(List<Vector3> origins,Vector3 up,int kind)
        {
            if(origins.Count==0)return;
            var chips=new GameObject("Tile fragments").AddComponent<ParticleSystem>();
            chips.transform.SetParent(transform,false);
            chips.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=chips.main;main.loop=false;main.duration=.65f;main.maxParticles=origins.Count*5;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.stopAction=ParticleSystemStopAction.Destroy;
            var emission=chips.emission;emission.enabled=false;
            var sizes=chips.sizeOverLifetime;sizes.enabled=true;sizes.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
            var force=chips.forceOverLifetime;force.enabled=true;force.space=ParticleSystemSimulationSpace.World;
            force.x=-up.x*14;force.y=-up.y*14;force.z=-up.z*14;
            var renderer=chips.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;
            renderer.mesh=front.GetComponent<MeshFilter>().sharedMesh;renderer.sharedMaterial=tiles[kind];
            chips.Play();
            foreach(var origin in origins)for(int i=0;i<5;i++){
                var spread=Vector3.ProjectOnPlane(Random.insideUnitSphere,up);
                var data=new ParticleSystem.EmitParams{position=origin+spread*.8f+up*.12f,velocity=up*Random.Range(3f,6f)+spread*2,
                    startLifetime=Random.Range(.4f,.65f),startSize=Random.Range(.16f,.42f),rotation=Random.Range(0f,360f)};
                chips.Emit(data,1);
            }
        }
        IEnumerator ParticleBurst(Vector3 center,float radius)
        {
            if(!bombSmoke){bombSmoke=Mat("BlackSmoke");bombSmoke.SetColor("_SmokeTint",Color.white);}
            var cloud=new GameObject("White blast particles").AddComponent<ParticleSystem>();
            cloud.transform.SetParent(transform,false);cloud.transform.position=center;
            cloud.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=cloud.main;main.loop=false;main.maxParticles=1400;main.startLifetime=.6f;main.startSpeed=0;
            var emission=cloud.emission;emission.enabled=false;
            var shape=cloud.shape;shape.enabled=false;
            cloud.GetComponent<ParticleSystemRenderer>().sharedMaterial=bombSmoke;
            var particles=new ParticleSystem.Particle[1400];
            var offsets=new Vector3[particles.Length];
            for(int i=0;i<particles.Length;i++){
                offsets[i]=Random.insideUnitSphere*radius;
                particles[i].startSize=Random.Range(.28f,.95f);particles[i].startLifetime=particles[i].remainingLifetime=1;
            }
            for(float age=0;age<.6f;){
                float spread=Mathf.SmoothStep(0,1,age/.3f);
                var tint=new Color(1,1,1,.75f*(1-Mathf.Clamp01((age-.3f)/.3f)));
                for(int i=0;i<particles.Length;i++){particles[i].position=offsets[i]*spread;particles[i].startColor=tint;}
                cloud.SetParticles(particles,particles.Length);
                yield return null;if(running || ended)age+=Time.deltaTime;
            }
            Destroy(cloud.gameObject);
        }
        IEnumerator Shatter(Vector3 center)
        {
            var parts=new Transform[8];var speeds=new Vector3[8];
            for(int i=0;i<8;i++){
                var d=new Vector3((i&1)-.5f,((i>>1)&1)-.5f,((i>>2)&1)-.5f);
                parts[i]=Shape("Demon shard",PrimitiveType.Cube,transform,tiles[2],center+d,Vector3.one*.85f);
                speeds[i]=d*4+gravity.Up*2;
            }
            float t=0;
            while(t<.45f){yield return null;if(!running && !ended)continue;
                float dt=Time.deltaTime;t+=dt;
                for(int i=0;i<8;i++){speeds[i]+=gravity.Down*8*dt;parts[i].position+=speeds[i]*dt;
                    parts[i].Rotate(100*dt,160*dt,0);parts[i].localScale=Vector3.one*(.85f*Mathf.Clamp01(1-t/.45f));}
            }
            foreach(var part in parts)Destroy(part.gameObject);
        }
        bool TouchesDemon(Vector3 from,Vector3 to,Vector3 radius,out Demon found)
        {
            Vector3 step=to-from;float length=step.magnitude;
            foreach(var demon in demons.Values){
                var bounds=demon.bounds;bounds.Expand(radius*2);
                if(!bounds.Contains(to) && !(length>.0001f && bounds.IntersectRay(new Ray(from,step/length),out float d) && d<=length))continue;
                found=demon;return true;
            }
            found=null;return false;
        }
        void CheckDemonContact(Vector3 previous)
        {
            Vector3 u=gravity.Up;
            Vector3 radius=Vector3.one*.275f+new Vector3(Mathf.Abs(u.x),Mathf.Abs(u.y),Mathf.Abs(u.z))*.275f;
            if(!TouchesDemon(previous,runner.position,radius,out var demon))return;
            demon.contactEnd=elapsed+.25f;
            demon.hp-=10;
            demon.label.enabled=false;
            if(demon.hp<=0){
                demon.renderer.GetPropertyBlock(contactProperties);
                contactProperties.SetFloat("_Contact",1);
                contactProperties.SetFloat("_Opacity",1);
                demon.renderer.SetPropertyBlock(contactProperties);
                BreakDemon(demon.cell,demon,true,.12f);
            }else demon.label.SetText("{0}",demon.hp);
            BeginKnockback(5);
            tileAndPickupSound.PlayOneShot(effects["Red"]);
        }
        void BeginKnockback(int tilesBack)
        {
            flightTiles=tilesBack;flightStart=runner.position;flightTime=0;flightUp=gravity.Up;
            standingPad=null;velocity=Vector3.zero;
        }
        bool Knockback(float dt)
        {
            if(flightTime<0)return false;
            flightTime+=dt;float t=Mathf.Clamp01(flightTime/(.9f/Mathf.Sqrt(JumpGravityMultiplier)));
            var pos=flightStart-Vector3.forward*(flightTiles*TileSize*t)+flightUp*(4*ReboundHeight*t*(1-t));
            pos.x=Mathf.Clamp(pos.x,-RunnerLimit,RunnerLimit);pos.y=Mathf.Clamp(pos.y,-RunnerLimit,RunnerLimit);
            BlockPadSides(runner.position,ref pos);runner.position=pos;if(t>=1)flightTime=-1;return true;
        }
        void SetBombCount(int count)
        {
            bombs=count;bombCountLabel.SetText("{0}",bombs);
            UpdateBombRange();
        }
        void UpdateBombRange()
        {
            bombRing.enabled=running && !ended && bombs>0;
            bombRing.transform.SetPositionAndRotation(runner.position-gravity.Up*.46f,Quaternion.LookRotation(Vector3.forward,gravity.Up));
        }
        void UpdateEncounterVisuals()
        {
            UpdateBombRange();
            magnetRing.enabled=running && !ended && elapsed<magnetUntil;
            magnetRing.transform.SetPositionAndRotation(runner.position-gravity.Up*.48f,Quaternion.FromToRotation(Vector3.up,gravity.Up));
            foreach(var demon in demons.Values){
                float remaining=Mathf.Max(0,demon.contactEnd-elapsed);
                float opacity=gravity.IsWarning?1-Mathf.SmoothStep(0,1,gravity.TransitionProgress):Mathf.SmoothStep(0,1,(elapsed-floorChangedAt)/.3f);
                float pulse=elapsed<demon.pulseEnd?Mathf.Sin((elapsed-demon.pulseStart)*Mathf.PI/.16f):0;
                demon.visualScale=1+.045f*pulse*pulse*Mathf.Clamp01((demon.pulseEnd-elapsed)/.08f);
                demon.cube.localScale=Vector3.one*demon.visualScale;
                demon.label.alpha=opacity;
                contactProperties.SetFloat("_Opacity",opacity);
                contactProperties.SetFloat("_DemonHP",demon.hp);
                contactProperties.SetFloat("_BeamContact",demon==beamTarget?1:0);
                {
                    contactProperties.SetFloat("_Contact",remaining*4);
                    demon.renderer.SetPropertyBlock(contactProperties);
                    demon.label.enabled=remaining<=0;
                }
                if(remaining>0)continue;
                Vector3 delta=view.transform.position-demon.cube.position;
                Vector3 abs=new Vector3(Mathf.Abs(delta.x),Mathf.Abs(delta.y),Mathf.Abs(delta.z));
                int axis=abs.x>abs.y && abs.x>abs.z?0:abs.y>abs.z?1:2;
                Vector3 normal=Vector3.zero;normal[axis]=Mathf.Sign(delta[axis]);
                demon.label.transform.position=demon.cube.position+normal*(demon.bounds.extents[axis]*demon.visualScale+.008f);
                Vector3 up=Vector3.ProjectOnPlane(view.transform.up,normal);
                if(up.sqrMagnitude<.001f)up=Vector3.ProjectOnPlane(view.transform.forward,normal);
                demon.label.transform.rotation=Quaternion.LookRotation(-normal,up);
            }
        }
    }
}
