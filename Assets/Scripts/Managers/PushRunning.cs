using System.Collections.Generic;
using TMPro;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NeonArcade
{
    public sealed partial class PushRunning : MonoBehaviour
    {
        enum Difficulty { Easy, Normal, Hard }
        Difficulty difficulty=Difficulty.Normal;
        bool wallCatchingUp,levelSelected;
        TMP_Text pausedLevel;
        GameObject resultGear;
        Button roundStart;
        CanvasGroup startAppearance;
        readonly CanvasGroup[] levelAppearance=new CanvasGroup[3];
        RectTransform difficultyMenu;
        readonly Button[] levelButtons=new Button[3];
        internal const int Width=10;
        const int RearExtensionRows=15;
        const int Border=3, FloorWidth=Width+2*Border, FirstPlayableRow=RearExtensionRows+8;
        readonly float[] rowSpeeds=new float[Rows], rowOffsets=new float[Rows];
        static float Lane(int x)=>(x-Border+.5f)*TileSize-Half;
        int FloorIndex(float lane,int row)=>Mathf.Clamp(Mathf.FloorToInt((lane-rowOffsets[row]+Half)/TileSize)+Border,0,FloorWidth-1);
        const int TileSize=2, Rows=RearExtensionRows+218, Finish=Rows*TileSize;
        const float Half=Width*TileSize*.5f, WallSpeed=2*TileSize;
        const float JumpGravityMultiplier=3f, ReboundHeight=3f;
        const float RunnerLimit=Half-.55f, CameraLimit=Half-.1f, LaneLimit=Half-TileSize*.5f, ItemLaunchSpeed=7.9f;
        public VolumeProfile volumeProfile;
        public Material[] tilePalette;
        public Material visorMaterial;
        public Material diamondMaterial,starMaterial;
        Material magnetShell;
        readonly Material[] tiles=new Material[7];
        readonly List<Material> materials=new List<Material>();
        readonly Renderer[,,] surfaces=new Renderer[4,Rows,FloorWidth];
        readonly int[,] floorKinds=new int[Rows,FloorWidth];
        readonly bool[] exposed=new bool[Rows];
        readonly List<Pickup> pickups=new List<Pickup>();
        readonly Material[] gems=new Material[4];
        readonly List<Vector2Int> changed=new List<Vector2Int>();

        readonly Dictionary<string,AudioClip> effects=new Dictionary<string,AudioClip>();
        static readonly TileColor[] kinds={TileColor.Green,TileColor.Green,TileColor.Red,TileColor.Yellow,TileColor.Blue};
        static readonly string[] words={"","+1","Push!","Jump!","Speed ↑"};
        static readonly string[] TileSounds={null,"Green","Red","Yellow","Blue"};
        AudioSource tileAndPickupSound,gravitySound;
        GravityManager gravity;
        AudioSource music;
        bool musicStarted;
        void SetupEffects()
        {
            var track=new GameObject("PushRunning music");
            track.transform.SetParent(transform,false);
            music=track.AddComponent<AudioSource>();
            music.playOnAwake=false;music.loop=true;
            music.clip=Resources.Load<AudioClip>("Audio/shootingStar");
            track.AddComponent<PushRunningMusicGain>();
            SetMusicVolume(GameMenuOptions.MusicVolume);
            foreach(var clip in Resources.LoadAll<AudioClip>("Audio/Arcade"))effects.Add(clip.name,clip);
            tileAndPickupSound=gameObject.AddComponent<AudioSource>();
            gravitySound=gameObject.AddComponent<AudioSource>();
            tileAndPickupSound.playOnAwake=gravitySound.playOnAwake=false;
            wallBumpSound=SoundSource("PushWallBump",false);
            wallBumpSound.pitch=0.65f;
            gravitySound.clip=effects["GravityShift"];
            SetEffectsVolume(GameMenuOptions.EffectsVolume);
            GameMenuOptions.EffectsVolumeChanged+=SetEffectsVolume;
        }
        void SetMusicVolume(float volume)=>music.volume=1.5f*volume;
        void SetEffectsVolume(float volume)
        {
            tileAndPickupSound.volume=gravitySound.volume=wallBumpSound.volume=volume;
        }
        void GravityAudio(float previous)
        {
            float start=gravity.NextChange-2;
            if(previous<start && elapsed>=start && elapsed<gravity.NextChange){
                gravitySound.time=elapsed-start;
                gravitySound.Play();
            }
            if(elapsed>=gravity.NextChange)gravitySound.Stop();
        }
        Transform front,rear,runner;
        Material numberWallSkin,spikeWallSkin;
        Camera view;
        TextMeshPro number;
        Mesh magnet,cone;
        GravityWarning warning;
        Transform footPad;
        int previewFace=-1;
        readonly int[,] plannedKinds=new int[Rows,FloorWidth];
        readonly List<Vector2Int> newPreview=new List<Vector2Int>();
        internal bool Playing=>running && !ended;
        internal Vector3 WarningCenter=>Vector3.forward*((frontZ+rearZ)*.5f);
        internal Vector3 WarningExtents=>new Vector3(Half,Half,(frontZ-rearZ)*.5f);
        float frontZ=(RearExtensionRows+18)*TileSize,rearZ,elapsed,shotTime,nextRoll=13,magnetUntil,speedUntil;
        float yaw,pitch=15,zoom=3;
        bool fastFall,wasGrounded=true;
        GameObject menu,pauseMenu;
        TMP_Text hudEnergy,caption,actionLabel;
        Quaternion Heading=>Quaternion.LookRotation(Vector3.forward,gravity.Up)*Quaternion.Euler(0,yaw,0);
        int energy,floor=-1;
        bool running,ended,won,started;
        float countdown=3;
        TMP_Text countdownLabel,pauseHint;
        Vector3 velocity;
        Vector2Int lastTile=new Vector2Int(-1,-1);
        static readonly Vector3[] Inward={Vector3.up,Vector3.down,Vector3.right,Vector3.left};
        Material Mat(string resource)
        {
            var m=new Material(Resources.Load<Shader>(resource));materials.Add(m);return m;
        }
        const float ActorOpacity=.5f;
        Material TranslucentLit(Material source)
        {
            var material=new Material(source);
            materials.Add(material);
            material.SetFloat("_Surface",1);
            material.SetFloat("_ZWrite",0);
            material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetOverrideTag("RenderType","Transparent");
            material.renderQueue=(int)RenderQueue.Transparent;
            Color color=material.GetColor("_BaseColor");color.a=ActorOpacity;
            material.SetColor("_BaseColor",color);
            material.SetShaderPassEnabled("ShadowCaster",false);
            return material;
        }
        Material raisedGreenSkin, wallTileSkin;
        Material Surface(Color core,Color rim)
        {
            var m=Mat("DestroyBlocksCorridor");m.SetColor("_Panel",core);m.SetColor("_Trim",rim);return m;
        }
        Transform Shape(string label,PrimitiveType kind,Transform parent,Material mat,Vector3 pos,Vector3 size)
        {
            var go=GameObject.CreatePrimitive(kind);go.name=label;
            go.GetComponent<Collider>().enabled=false;
            var t=go.transform;t.SetParent(parent,false);t.localPosition=pos;t.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=mat;return t;
        }
        static Vector3 Right(Vector3 up)=>Vector3.Cross(up,Vector3.forward);
        static Vector3 Cell(int face,float lane,float z)=>-Inward[face]*Half+Right(Inward[face])*lane+Vector3.forward*z;
        void Start()
        {
            Time.timeScale=1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            Shader.SetGlobalTexture("_DemonTileIcon",Resources.Load<Texture2D>("DemonIcon"));
            SetupEffects();
            gravity=gameObject.AddComponent<GravityManager>();gravity.StartTunnel(13);
            var cameraObject=new GameObject("Runner camera");view=cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();view.nearClipPlane=.05f;view.fieldOfView=72;view.farClipPlane=Finish+10;
            view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=Color.black;
            view.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            var volume=gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.sharedProfile=volumeProfile;
            Color[] colors={Color.gray*.16f,Color.green,Color.red,Color.yellow,new Color(.04f,.45f,1),Color.white,Color.black};
            for(int i=0;i<colors.Length;i++)tiles[i]=Surface(i==5?Color.white:colors[i]*.055f,i==5?Color.white:colors[i]);
            wallTileSkin=Surface(colors[0]*.055f,Color.white*.55f);
            raisedGreenSkin=Surface(colors[1]*.055f,colors[1]);
            raisedGreenSkin.SetFloat("_GridStrength",0);
            tilePalette=(Material[])tilePalette.Clone();
            var jumpMaterial=new Material(tilePalette[(int)TileColor.Yellow]);
            jumpMaterial.SetFloat("_TrackForward",1);materials.Add(jumpMaterial);tilePalette[(int)TileColor.Yellow]=jumpMaterial;
            var plainGreen=new Material(tilePalette[(int)TileColor.Green]);
            plainGreen.SetTexture("_LabelTex",Texture2D.blackTexture);
            materials.Add(plainGreen);tilePalette[(int)TileColor.Green]=plainGreen;
            numberWallSkin=Mat("PushWall");front=Shape("Distance wall",PrimitiveType.Cube,transform,numberWallSkin,Vector3.forward*frontZ,new Vector3(2*Half,2*Half,.12f));
            number=new GameObject("Distance").AddComponent<TextMeshPro>();number.transform.SetParent(transform,false);
            number.alignment=TextAlignmentOptions.Center;number.fontSize=22;number.fontStyle=FontStyles.Bold;
            number.rectTransform.sizeDelta=new Vector2(9,4);materials.Add(ArcadeMenu.Neon(number,Color.red));
            spikeWallSkin=Mat("PushWall");var devil=spikeWallSkin;devil.SetFloat("_Spikes",1);devil.SetTexture("_Icon",Resources.Load<Texture2D>("DemonIcon"));
            rear=new GameObject("Spike wall").transform;rear.SetParent(transform,false);
            Shape("Demon",PrimitiveType.Cube,rear,devil,Vector3.zero,new Vector3(2*Half,2*Half,.12f));
            cone=SpikeMesh();
            for(int x=0;x<Width;x++)for(int y=0;y<Width;y++){
                var spike=new GameObject("Spike");spike.transform.SetParent(rear,false);spike.transform.localPosition=new Vector3((x+.5f)*TileSize-Half,(y+.5f)*TileSize-Half,.06f);
                spike.AddComponent<MeshFilter>().sharedMesh=cone;spike.AddComponent<MeshRenderer>().sharedMaterial=tiles[2];
            }
            magnet=MagnetField.MakeHorseshoe();
            gems[0]=Mat("Magnet");
            gems[0].SetColor("_Tint",diamondMaterial.GetColor("_BaseColor")*2.5f);
            gems[1]=Mat("Magnet");
            gems[1].SetColor("_Tint",new Color(2.6f,1.6f,.22f));
            gems[1].SetFloat("_Opacity",1);gems[1].SetFloat("_Cull",(float)CullMode.Back);
            UpdateStarGlow();
            gems[2]=Mat("Magnet");gems[2].SetColor("_Tint",new Color(1,.035f,.045f));
            gems[3]=Mat("Magnet");gems[3].SetColor("_Tint",new Color(.035f,.22f,1));
            magnetShell=Mat("Magnet");magnetShell.SetFloat("_Outline",1);
            foreach(var gem in new[]{gems[0],gems[2],gems[3],magnetShell}){
                gem.SetFloat("_Opacity",ActorOpacity);gem.SetFloat("_Cull",(float)CullMode.Back);
            }
            gems[0].SetFloat("_Opacity",1);
            runner=new GameObject("Runner").transform;runner.SetParent(transform,false);runner.position=new Vector3(TileSize*.5f,-RunnerLimit,RearExtensionRows*TileSize+5);
            var aura=Mat("PlayerAura");aura.SetColor("_BeamTint",Color.white);
            aura.SetFloat("_Opacity",ActorOpacity);aura.SetFloat("_DepthWrite",0);
            aura.SetOverrideTag("RenderType","Transparent");aura.renderQueue=(int)RenderQueue.Transparent;
            // Match the DestroyBlocks silhouette at the runner's gameplay height.
            const float scale=1.1f/1.8f;
            Shape("Capsule Visual",PrimitiveType.Capsule,runner,aura,Vector3.zero,new Vector3(.7f,.9f,.7f)*scale);
            Shape("Forward Visor",PrimitiveType.Cube,runner,TranslucentLit(visorMaterial),new Vector3(0,.45f,.29f)*scale,new Vector3(.46f,.16f,.16f)*scale);
            warning=gameObject.AddComponent<GravityWarning>();warning.SetTunnel(this);
            footPad=Shape("Gravity Warning Foot Pad",PrimitiveType.Quad,transform,Mat("GravityFootPad"),Vector3.zero,Vector3.one*.95f);
            footPad.gameObject.SetActive(false);
            for(int row=FirstPlayableRow;row<Rows-1;row++)rowSpeeds[row]=Random.Range(0,4)*.6f*(Random.value<.5f?-1:1);
            BuildPresentation();BuildRouteArrows();BuildRayGun();BuildEncounter();BuildMenu();number.SetText("{0}",WallPoints);RefreshTiles();Pose(false);
        }
        static Mesh SpikeMesh()
        {
            var v=new Vector3[14];var tri=new int[36];v[0]=Vector3.forward*.85f;
            for(int i=0;i<=12;i++){float a=i*Mathf.PI/6;v[i+1]=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*.37f;
                if(i<12){tri[i*3]=0;tri[i*3+1]=i+1;tri[i*3+2]=i+2;}}
            var mesh=new Mesh();mesh.vertices=v;mesh.triangles=tri;mesh.RecalculateNormals();return mesh;
        }
        readonly Stack<Renderer> recycledTiles=new Stack<Renderer>();
        readonly int[] diamondsPlaced=new int[Rows],diamondQuotas=new int[Rows];
        readonly int[] raisedGreenColumn=new int[Rows];
        int firstRow,lastRow;
        void StreamRow(int row,bool load)
        {
            for(int side=0;side<4;side++)for(int x=0;x<FloorWidth;x++){
                var surface=surfaces[side,row,x];
                if(!load){
                    if(surface.TryGetComponent<TileController>(out var tile))tile.enabled=false;
                    surface.gameObject.SetActive(false);surface.SetPropertyBlock(null);
                    recycledTiles.Push(surface);surfaces[side,row,x]=null;
                    plannedKinds[row,x]=0;continue;
                }
                surface=recycledTiles.Count>0?recycledTiles.Pop():Shape("Tunnel tile",PrimitiveType.Cube,transform,tiles[0],Vector3.zero,Vector3.one).GetComponent<Renderer>();
                surface.sharedMaterial=side==(int)gravity.Direction?tiles[0]:wallTileSkin;
                surface.transform.position=Cell(side,Lane(x),(row+.5f)*TileSize)-Inward[side]*.04f;
                surface.transform.localScale=side<2?new Vector3(TileSize,.08f,TileSize):new Vector3(.08f,TileSize,TileSize);
                surface.gameObject.SetActive(x>=Border && x<Border+Width);surfaces[side,row,x]=surface;
            }
        }
        readonly int[] padGreenCount=new int[Rows],padCandidatesLeft=new int[Rows];
        static bool IsPadRow(int row)=>row>=FirstPlayableRow && (row-RearExtensionRows+1)%10==0;
        readonly bool[,,] blastedTiles=new bool[4,Rows,FloorWidth];
        void RefreshTiles()
        {
            int next=(int)gravity.Direction;bool repaint=floor!=next || elapsed>=nextRoll;
            if(elapsed>=nextRoll)nextRoll+=13;
            if(floor!=next){
                if(floor>=0)floorChangedAt=elapsed;
                // Only falling speed belongs to the new floor. Walking is driven separately by input.
                velocity=Vector3.Project(velocity,Inward[next]);
                fastFall=false;
                lastTile=new Vector2Int(-1,-1);
            }
            changed.Clear();
            int start=Mathf.Clamp(Mathf.FloorToInt(rearZ/TileSize),0,Rows);
            int end=Mathf.Clamp(Mathf.CeilToInt(frontZ/TileSize),start,Rows);
            for(int z=firstRow;z<Mathf.Min(start,lastRow);z++){
                UpdateRow(z,next,false,false);StreamRow(z,false);exposed[z]=false;
            }
            firstRow=start;lastRow=end;
            for(int z=start;z<end;z++){
                bool visible=z*TileSize<frontZ && (z+1)*TileSize>rearZ;
                if(!repaint && exposed[z]==visible)continue;
                if(!exposed[z])StreamRow(z,true);
                rowOffsets[z]=FloorOffset(z);
                diamondsPlaced[z]=0;diamondQuotas[z]=z>=FirstPlayableRow?DiamondQuota(z):0;raisedGreenColumn[z]=-1;
                exposed[z]=visible;
                UpdateRow(z,next,visible,repaint);
                for(int x=0;x<FloorWidth;x++){
                    if(floor>=0){
                        var old=surfaces[floor,z,x];
                        old.transform.position=Cell(floor,Lane(x),(z+.5f)*TileSize)-Inward[floor]*.04f;
                        old.gameObject.SetActive(x>=Border && x<Border+Width);
                        if(old.TryGetComponent<TileController>(out var previous))previous.enabled=false;
                        old.SetPropertyBlock(null);old.sharedMaterial=floor==next?tiles[0]:wallTileSkin;
                    }
                    if(z==Rows-1){
                        for(int side=0;side<4;side++)surfaces[side,z,x].sharedMaterial=tiles[visible && !blastedTiles[side,z,x]?5+(x%2):0];
                    }else if(blastedTiles[next,z,x]){
                        floorKinds[z,x]=0;Blacken(surfaces[next,z,x]);
                    }else if(visible && z<FirstPlayableRow){
                        floorKinds[z,x]=1;
                        TileVisual(surfaces[next,z,x]).SetColor(TileColor.Green);
                    }else if(visible)changed.Add(new Vector2Int(x,z));
                }
            }
            floor=next;
            // Shuffle only newly exposed cells between full floor refreshes.
            for(int i=changed.Count-1;i>0;i--){int j=Random.Range(0,i+1);var a=changed[i];changed[i]=changed[j];changed[j]=a;}
            foreach(var cell in changed){padGreenCount[cell.y]=0;padCandidatesLeft[cell.y]=0;}
            foreach(var cell in changed)
                if(IsPadRow(cell.y) && Mathf.Abs(Lane(cell.x)+rowOffsets[cell.y])<=LaneLimit)padCandidatesLeft[cell.y]++;
            float offset=Random.value;
            for(int i=0;i<changed.Count;i++){
                float f=(i+offset)/changed.Count;int kind=TileKind(f);
                var cell=changed[i];floorKinds[cell.y,cell.x]=kind;var surface=surfaces[next,cell.y,cell.x];
                if(previewFace==next && plannedKinds[cell.y,cell.x]!=0){
                    kind=plannedKinds[cell.y,cell.x];floorKinds[cell.y,cell.x]=kind;
                }
                if(IsPadRow(cell.y) && Mathf.Abs(Lane(cell.x)+rowOffsets[cell.y])<=LaneLimit){
                    if(padGreenCount[cell.y]+padCandidatesLeft[cell.y]<=3)kind=1;
                    if(kind==1)padGreenCount[cell.y]++;
                    padCandidatesLeft[cell.y]--;
                    floorKinds[cell.y,cell.x]=kind;
                }
                // Leave the starting capsule a clear tile before the rear wall begins moving.
                if(elapsed==0 && kind==2 && cell.x==Width/2 && cell.y==(int)(runner.position.z/TileSize)){
                    kind=1;floorKinds[cell.y,cell.x]=kind;
                }
                if(kind==2)Blacken(surface);
                else TileVisual(surface).SetColor(kinds[kind]);
                if(kind==1){
                    if(diamondsPlaced[cell.y]<diamondQuotas[cell.y]){
                        SpawnItem(0,cell.y,cell.x);diamondsPlaced[cell.y]++;
                    }
                    if(difficulty==Difficulty.Hard && raisedGreenColumn[cell.y]<0 && Mathf.Abs(Lane(cell.x)+rowOffsets[cell.y])<=LaneLimit)
                        raisedGreenColumn[cell.y]=cell.x;
                }
                if(kind==2)SpawnDemon(cell);
            }
        }
        TileController TileVisual(Renderer surface)
        {
            if(!surface.TryGetComponent<TileController>(out var tile)){
                tile=surface.gameObject.AddComponent<TileController>();
                tile.GetComponent<BoxCollider>().enabled=false;tile.palette=tilePalette;
            }
            return tile;
        }
        void GravityPreview()
        {
            footPad.gameObject.SetActive(gravity.IsWarning);
            if(!gravity.IsWarning){
                if(previewFace>=0){System.Array.Clear(plannedKinds,0,plannedKinds.Length);previewFace=-1;warning.Display(false,gravity.Down);}
                return;
            }
            previewFace=(int)gravity.PlannedDirection;
            warning.Display(true,-Inward[previewFace]);
            newPreview.Clear();
            for(int z=firstRow;z<Mathf.Min(lastRow,Rows-1);z++)for(int x=0;x<FloorWidth;x++){
                if(blastedTiles[previewFace,z,x])continue;
                if(exposed[z] && z>=FirstPlayableRow){
                    if(plannedKinds[z,x]==0)newPreview.Add(new Vector2Int(x,z));
                }else if(plannedKinds[z,x]!=0){
                    plannedKinds[z,x]=0;
                    var surface=surfaces[previewFace,z,x];
                    Blacken(surface,true);
                }
            }
            for(int i=newPreview.Count-1;i>0;i--){int j=Random.Range(0,i+1);var a=newPreview[i];newPreview[i]=newPreview[j];newPreview[j]=a;}
            float offset=Random.value;
            for(int i=0;i<newPreview.Count;i++){
                var cell=newPreview[i];float f=(i+offset)/newPreview.Count;
                int kind=TileKind(f);
                plannedKinds[cell.y,cell.x]=kind;
                var surface=surfaces[previewFace,cell.y,cell.x];
                if(kind==2)Blacken(surface,true);
                else TileVisual(surface).ShowGravityPreview(kinds[kind]);
            }
            // NeonArcade fades the current inscriptions while the next floor is previewed.
            for(int z=firstRow;z<Mathf.Min(lastRow,Rows-1);z++)if(exposed[z] && z>=FirstPlayableRow)
                for(int x=0;x<FloorWidth;x++)
                    if(plannedKinds[z,x]!=2 && surfaces[floor,z,x].sharedMaterial!=tiles[0])TileVisual(surfaces[floor,z,x]).ShowTransition(true,kinds[plannedKinds[z,x]],3*gravity.TransitionProgress);
        }
        void Update()
        {
            if(view==null)return;
            RefreshBinding(PlayAction.RunFire,fireHint,fireBindingIcon,ref displayedFireBinding);
            RefreshBinding(PlayAction.RunJump,jumpHint,jumpBindingIcon,ref displayedJumpBinding);
            RefreshBinding(PlayAction.RunBomb,bombHint,bombBindingIcon,ref displayedBombBinding);
            if(ended || ControlSettings.Blocking)return;
            if(!started && levelSelected){
                var choice=levelButtons[(int)difficulty];
                float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*5f);
                choice.image.color=Color.Lerp(DestroyBlocksMenu.levelColors[(int)difficulty],Color.white,.20f+.35f*pulse);
                choice.transform.localScale=Vector3.one*(1.025f+.035f*pulse);
            }
            if(pauseMenu.activeSelf && Keyboard.current!=null){
                if(Keyboard.current.yKey.wasPressedThisFrame){LeaveRunner();return;}
                if(Keyboard.current.nKey.wasPressedThisFrame){SetPlaying(true);return;}
            }
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true && started){SetPlaying(!running);return;}
            if(!running)return;
            if(countdown>0){
                countdown=Mathf.Max(0,countdown-Time.deltaTime);
                countdownLabel.SetText("{0}",Mathf.CeilToInt(countdown));
                countdownLabel.enabled=countdown>0;
                AimCamera();
                ShowRouteArrows(countdown>0);
                if(countdown==0){
                    music.Play();
                    musicStarted=true;
                }
                return;
            }
            var look=(Mouse.current?.delta.ReadValue()??Vector2.zero)*.12f;
            yaw+=look.x;pitch=Mathf.Clamp(pitch-look.y,-25,65);
            if(PlayBindings.Read(PlayAction.RunZoomIn,true))zoom=Mathf.Max(1.2f,zoom-.6f);
            if(PlayBindings.Read(PlayAction.RunZoomOut,true))zoom=Mathf.Min(8,zoom+.6f);
            float dt=Time.deltaTime,oldTime=elapsed;elapsed+=dt;
            GravityAudio(oldTime);
            gravity.Tick(elapsed);
            frontZ=Mathf.Min(Finish,frontZ+WallSpeed*dt);AdvanceSpikeWall(dt);


            if(floor!=(int)gravity.Direction && flightTime<0)CheckDemonContact(runner.position);
            RefreshTiles();MoveFloor();GravityPreview();UpdateDemonHeights();UpdateAirPads(dt);MoveRunner(dt,PlayBindings.Read(PlayAction.RunJump,true));AimCamera();bool hit=FireLaser(dt);number.SetText("{0}",WallPoints);
            if(PlayBindings.Read(PlayAction.RunBomb,true))UseBomb();
            MoveItems(dt);
            if(frontZ>=Finish && runner.position.z>=Finish-TileSize && Vector3.Dot(runner.position,Inward[floor])<=-Half+.56f){ended=won=true;}
            else if(runner.position.z<=rearZ+1.15f){ended=true;}
            if(ended) {gravitySound.Stop();SetPlaying(false);if(!won)tileAndPickupSound.PlayOneShot(spikeSound);}
            Pose(hit);
        }
        void MoveRunner(float dt,bool jump)
        {
            if(Knockback(dt))return;
            Vector3 up=Inward[floor];var pos=runner.position;
            // Walking is applied separately. Carry only vertical momentum into the rotating gravity frame.
            velocity=Vector3.Project(velocity,gravity.Up);
            bool onPad=standingPad!=null;
            bool grounded=onPad || (Vector3.Dot(pos,up)<=-Half+.58f && Vector3.Dot(velocity,up)<=.001f);
            var input=new Vector2((PlayBindings.Read(PlayAction.RunRight)?1:0)-(PlayBindings.Read(PlayAction.RunLeft)?1:0),
                (PlayBindings.Read(PlayAction.RunForward)?1:0)-(PlayBindings.Read(PlayAction.RunBackward)?1:0));
            input=Vector2.ClampMagnitude(input,1);

            if(grounded && !wasGrounded)PlayerVisualEffects.PulseAt(pos-up*.51f,up);
            wasGrounded=grounded;
            if(grounded){
                int z=Mathf.Clamp(Mathf.FloorToInt(pos.z/TileSize),0,Rows-1);
                int x=FloorIndex(Vector3.Dot(pos,Right(up)),z);
                var cell=new Vector2Int(x,z);
                bool padJump=false;
                if(!onPad && cell!=lastTile && exposed[z] && z<Rows-1){
                    lastTile=cell;int kind=floorKinds[z,x];
                    if(kind>=3){
                        var tile=surfaces[floor,z,x].GetComponent<TileController>();
                        tile.PlayContact(up);
                        var tint=tile.palette[(int)tile.Color].GetColor("_BaseColor");
                        TileEffectPopup.ShowAt(tile.transform.position+up*1.25f,words[kind],tint,view.transform);
                        tileAndPickupSound.PlayOneShot(effects[TileSounds[kind]]);
                    }
                    if(kind==3)padJump=true;
                    if(kind==4)speedUntil=elapsed+1.2f;
                }
                fastFall=false;
                if(jump || padJump)LaunchJump();
            }else {
                lastTile=new Vector2Int(-1,-1);
                if(jump){
                    fastFall=true;
                    float vertical=Vector3.Dot(velocity,gravity.Up);
                    velocity+=gravity.Up*(Mathf.Min(vertical,-2)-vertical);
                }
            }
            // Match the acceleration used to calculate the launch speed, including on the new floor.
            var acceleration=gravity.Down*gravity.normal*JumpGravityMultiplier*(fastFall?4:1);
            var walk=Heading*new Vector3(input.x,0,input.y)*14.625f;
            if(elapsed<speedUntil)walk=Vector3.forward*20+Vector3.Project(walk,Right(gravity.Up));
            pos+=(velocity+walk+acceleration*(dt*.5f))*dt;
            velocity+=acceleration*dt;
            if(Mathf.Abs(pos.x)>=RunnerLimit && pos.x*velocity.x>0)velocity.x=0;
            if(Mathf.Abs(pos.y)>=RunnerLimit && pos.y*velocity.y>0)velocity.y=0;
            pos.x=Mathf.Clamp(pos.x,-RunnerLimit,RunnerLimit);pos.y=Mathf.Clamp(pos.y,-RunnerLimit,RunnerLimit);
            Vector3 previous=runner.position;pos.z=Mathf.Min(pos.z,frontZ-.4f);BlockPadSides(previous,ref pos);LandOnPad(previous,ref pos);runner.position=pos;
            if(pos.z>=frontZ-.401f && frontZ<Finish){
                BeginKnockback(10);
                wallBumpPoint=pos;wallBumpAt=elapsed;wallBumpSound.Play();
            }else CheckDemonContact(previous);
        }
        void LaunchJump()
        {
            var up=gravity.Up;
            float launchSpeed=Mathf.Sqrt(2f*gravity.normal*JumpGravityMultiplier*ReboundHeight);
            fastFall=false;velocity=up*launchSpeed;
        }
        int TileKind(float fraction)
        {
            float demonShare=difficulty==Difficulty.Hard?.15f:difficulty==Difficulty.Easy?.05f:.10f;
            return fraction<demonShare?2:fraction<demonShare+.05f?3:1;
        }
        // Count from the first playable row so streaming and gravity repaints use the same quota.
        int ScaledItemCount(int opportunities)
        {
            int tenths=difficulty==Difficulty.Easy?10:difficulty==Difficulty.Normal?8:7;
            return (2*opportunities*tenths+5)/10;
        }
        static int Opportunities(int row,int interval)=>(row-RearExtensionRows+1)/interval-(FirstPlayableRow-RearExtensionRows)/interval;
        int ScheduledTotal(int row,int interval)
        {
            if(interval==30 && difficulty==Difficulty.Hard)return Opportunities(row,100);
            return ScaledItemCount(Opportunities(row,interval));
        }
        int ScheduledCopies(int row,int interval)=>ScheduledTotal(row,interval)-ScheduledTotal(row-1,interval);
        int DiamondTotal(int row)
        {
            int all=row-FirstPlayableRow+1+Opportunities(row,3)+Opportunities(row,15)+Opportunities(row,30);
            return ScaledItemCount(all)-ScheduledTotal(row,3)-ScheduledTotal(row,15)-ScheduledTotal(row,30);
        }
        int DiamondQuota(int row)=>DiamondTotal(row)-DiamondTotal(row-1);
        void AdvanceSpikeWall(float dt)
        {
            float gap=(runner.position.z-rearZ)/TileSize;
            if(difficulty!=Difficulty.Easy){
                float trigger=difficulty==Difficulty.Normal?40:30;
                if(gap>=trigger)wallCatchingUp=true;
                else if(gap<=trigger-10)wallCatchingUp=false;
            }
            rearZ+=WallSpeed*dt*(wallCatchingUp?3:1);
        }
        float FloorOffset(int row)=>Mathf.PingPong(rowSpeeds[row]*elapsed*(difficulty==Difficulty.Hard?1.5f:1f)+Border*TileSize,2*Border*TileSize)-Border*TileSize;
        void MoveFloor()
        {
            for(int z=firstRow;z<lastRow;z++){
                float offset=FloorOffset(z);
                rowOffsets[z]=offset;
                for(int x=0;x<FloorWidth;x++){
                    var tile=surfaces[floor,z,x];float lane=Lane(x)+offset;
                    bool visible=Mathf.Abs(lane)<Half+TileSize*.5f;
                    if(tile.gameObject.activeSelf!=visible)tile.gameObject.SetActive(visible);
                    if(visible)tile.transform.position=Cell(floor,lane,(z+.5f)*TileSize)-Inward[floor]*.04f;
                }
            }
        }
        void Pose(bool firing)
        {
            front.position=Vector3.forward*frontZ;rear.position=Vector3.forward*rearZ;
            spikeWallSkin.SetVector("_GravityUp",gravity.Up);
            number.transform.position=front.position-Vector3.forward*.09f;
            number.transform.rotation=Quaternion.LookRotation(Vector3.forward,gravity.Up);
            float glow=1-Mathf.SmoothStep(0,1,(elapsed-lastWallHit-.1f)/.18f);
            numberWallSkin.SetFloat("_LaserGlow",glow);
            number.color=Color.Lerp(Color.red,Color.yellow,glow);
            runner.rotation=Heading;
            footPad.SetPositionAndRotation(runner.position-gravity.Up*.53f,Quaternion.LookRotation(gravity.Up));
            AimCamera();
            UpdateOverlay(firing);
        }
        void AimCamera(){
            var pivot=runner.position+gravity.Up*.48f;
            float turn=started && countdown>1?360f*Mathf.SmoothStep(0,1,(3-countdown)*.5f):0;
            view.transform.rotation=Quaternion.AngleAxis(turn,gravity.Up)*Heading*Quaternion.Euler(pitch,0,0);
            var cam=pivot-view.transform.forward*zoom;
            cam.x=Mathf.Clamp(cam.x,-CameraLimit,CameraLimit);cam.y=Mathf.Clamp(cam.y,-CameraLimit,CameraLimit);
            cam.z=Mathf.Clamp(cam.z,rearZ+.15f,frontZ-.15f);
            view.transform.position=cam;
            // Anchor the receiver near the right edge at any game-view aspect ratio.
            const float depth=.58f;
            gun.position=view.ViewportToWorldPoint(new Vector3(.925f,.19f,depth));
            gun.rotation=Quaternion.LookRotation(view.ViewportToWorldPoint(new Vector3(.5f,.5f,25))-gun.position,view.transform.up);
        }
        void UpdateOverlay(bool firing){
            Locate(wallMarker,frontZ);Locate(spikeMarker,rearZ);Locate(playerIcon,runner.position.z);
            hudEnergy.text=energy.ToString();
            UpdatePresentation(firing);
            UpdateEncounterVisuals();
        }
        void SetPlaying(bool play)
        {
            if(play && !started && !levelSelected)return;
            if(play && !started && difficulty!=Difficulty.Normal){
                for(int i=pickups.Count-1;i>=0;i--)RemovePickup(i);
                System.Array.Clear(rowSpawned,0,Rows);
                nextRoll=0;RefreshTiles();
            }
            if(play)started=true;
            difficultyMenu.gameObject.SetActive(!started);
            resultGear.SetActive(ended);
            ShowRouteArrows(play && countdown>0);
            countdownLabel.enabled=play && countdown>0;
            pauseHint.enabled=play && !ended;
            if(gun)gun.gameObject.SetActive(play);
            if(!play){StopPresentation();magnetRing.enabled=bombRing.enabled=false;warning.Display(false,gravity.Down);footPad.gameObject.SetActive(false);}
            if(play)spikeAura.Play();else spikeAura.Pause();
            if(musicStarted){
                if(ended)music.Stop();
                else if(play)music.UnPause();
                else music.Pause();
            }
            running=play;
            bool paused=!play && started && !ended;
            pausedLevel.text=difficulty.ToString();
            pausedLevel.color=difficulty==Difficulty.Hard?Color.red:difficulty==Difficulty.Easy?Color.yellow:DestroyBlocksMenu.levelColors[1];
            pauseMenu.SetActive(paused);
            menu.SetActive(!play && !paused);
            Time.timeScale=paused?0:1;
            Cursor.lockState=play?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!play;
            caption.text=ended?(won?"Finish!":"Game Over"):"PushRunning";
            actionLabel.text=ended?"Replay":started?"Resume":"Start";
            if(play){tileAndPickupSound.UnPause();gravitySound.UnPause();wallBumpSound.UnPause();}
            else {tileAndPickupSound.Pause();gravitySound.Pause();wallBumpSound.Pause();}
        }
        RectTransform wallMarker,spikeMarker,playerIcon;
        const float RadarHalfWidth=330f;
        static RectTransform Ink(RectTransform parent,string name,float x,float y,float w,float h,Color color)
        {
            var r=ArcadeMenu.Rect(name,parent);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);
            var image=r.gameObject.AddComponent<Image>();image.raycastTarget=false;image.color=color;return r;
        }
        void BuildRadar(RectTransform root)
        {
            var bar=Ink(root,"Position bar",0,64,740,112,new Color(.018f,.035f,.065f,.92f));
            bar.anchorMin=bar.anchorMax=new Vector2(.5f,0);
            var pale=new Color(.44f,.68f,.76f);
            Ink(bar,"Track",0,-10,2*RadarHalfWidth,2,pale);
            for(int i=0;i<=10;i++)Ink(bar,"Distance tick",Mathf.Lerp(-RadarHalfWidth,RadarHalfWidth,i/10f),-12,2,7,pale);
            ArcadeMenu.Label(bar,"Start","START",TMP_Settings.defaultFontAsset,17,new Vector2(-RadarHalfWidth,-29),new Vector2(85,24));
            ArcadeMenu.Label(bar,"Finish","FINISH",TMP_Settings.defaultFontAsset,17,new Vector2(RadarHalfWidth,-29),new Vector2(85,24));
            wallMarker=Ink(bar,"Number wall",0,2,26,20,new Color(.95f,.46f,.95f));
            Ink(wallMarker,"Panel",0,0,21,15,new Color(.12f,.035f,.16f));
            var hash=ArcadeMenu.Label(wallMarker,"Number","#",TMP_Settings.defaultFontAsset,17,Vector2.zero,new Vector2(24,20));hash.color=Color.white;
            spikeMarker=ArcadeMenu.Rect("Spike wall",bar);
            var devil=spikeMarker.gameObject.AddComponent<RawImage>();devil.texture=Resources.Load<Texture2D>("DemonIcon");devil.raycastTarget=false;
            spikeMarker.sizeDelta=new Vector2(24,24);
            playerIcon=ArcadeMenu.Rect("Player capsule and pointer",bar);
            playerIcon.sizeDelta=new Vector2(27,40);playerIcon.anchoredPosition=new Vector2(0,34);
            var icon=playerIcon.gameObject.AddComponent<RawImage>();
            icon.texture=Resources.Load<Texture2D>("PushRunningPlayerMarker");
            icon.raycastTarget=false;
        }
        void Locate(RectTransform marker,float worldZ)
        {
            var pos=marker.anchoredPosition;
            pos.x=Mathf.Lerp(-RadarHalfWidth,RadarHalfWidth,worldZ/Finish);
            marker.anchoredPosition=pos;
        }
        void SelectLevel(Difficulty level)
        {
            levelSelected=true;difficulty=level;
            for(int i=0;i<levelButtons.Length;i++){
                levelButtons[i].image.color=DestroyBlocksMenu.levelColors[i];levelButtons[i].transform.localScale=Vector3.one;
                DestroyBlocksMenu.StyleLevel(levelButtons[i],levelAppearance[i],i==(int)level);
            }
            roundStart.interactable=true;startAppearance.alpha=1;
        }
        void LeaveRunner(){Time.timeScale=1;SceneManager.LoadScene("MainMenu");}
        void ReplayRunner(){Time.timeScale=1;SceneManager.LoadScene("PushRunning");}
        void BuildMenu()
        {
            new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule)).transform.SetParent(transform);
            var go=new GameObject("Runner HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            go.transform.SetParent(transform,false);go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scale=go.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1600,900);scale.matchWidthOrHeight=.5f;
            var root=(RectTransform)go.transform;var font=TMP_Settings.defaultFontAsset;
            pauseHint=ArcadeMenu.PauseHint(root,font,17);
            bombCountLabel=ArcadeMenu.Label(root,"Bomb inventory","0",font,30,Vector2.zero,new Vector2(230,65));
            bombCountLabel.rectTransform.anchorMin=bombCountLabel.rectTransform.anchorMax=new Vector2(1,.5f);
            bombCountLabel.rectTransform.anchoredPosition=new Vector2(-66,0);
            var inventory=bombCountLabel.rectTransform;
            RawImage Icon(RectTransform parent,string resource,Vector2 position,float size){
                var icon=ArcadeMenu.Rect(resource,parent);icon.sizeDelta=Vector2.one*size;icon.anchoredPosition=position;
                var image=icon.gameObject.AddComponent<RawImage>();image.texture=Resources.Load<Texture2D>(resource);image.raycastTarget=false;return image;
            }
            Icon(inventory,"PushRunningBombIcon",new Vector2(-45,0),45);
            bombBindingIcon=Icon(inventory,"KeyBinding",new Vector2(-57,52),32);
            bombHint=ArcadeMenu.Label(inventory,"Bomb control","",font,19,new Vector2(3,52),new Vector2(112,36));
            var weapon=ArcadeMenu.Rect("Ray gun controls",root);
            weapon.anchorMin=weapon.anchorMax=Vector2.one;
            weapon.anchoredPosition=new Vector2(-115,-60);
            Icon(weapon,"PushRunningRayGunIcon",new Vector2(-58,6),54);
            ArcadeMenu.Label(weapon,"Weapon","Ray gun",font,23,new Vector2(31,19),new Vector2(145,32));
            fireBindingIcon=Icon(weapon,"MouseBinding",new Vector2(-36,-19),30);
            fireHint=ArcadeMenu.Label(weapon,"Fire control","",font,18,new Vector2(42,-19),new Vector2(128,36));
            ArcadeMenu.Label(weapon,"Jump","Jump",font,23,new Vector2(31,-58),new Vector2(145,32));
            jumpBindingIcon=Icon(weapon,"MouseBinding",new Vector2(-36,-92),30);
            jumpHint=ArcadeMenu.Label(weapon,"Jump control","",font,18,new Vector2(42,-92),new Vector2(128,36));
            var energyTitle=ArcadeMenu.Label(root,"Energy title","Energy",font,26,Vector2.zero,new Vector2(320,38));
            energyTitle.rectTransform.anchorMin=energyTitle.rectTransform.anchorMax=new Vector2(.5f,1);
            energyTitle.rectTransform.anchoredPosition=new Vector2(0,-22);
            hudEnergy=ArcadeMenu.Label(root,"Energy","0",font,78,Vector2.zero,new Vector2(550,96));
            hudEnergy.rectTransform.anchorMin=hudEnergy.rectTransform.anchorMax=new Vector2(.5f,1);
            hudEnergy.rectTransform.anchoredPosition=new Vector2(0,-79);
            materials.Add(ArcadeMenu.Neon(hudEnergy,new Color(.55f,1,.9f)));
            countdownLabel=ArcadeMenu.Label(root,"Starting countdown","3",font,180,Vector2.zero,new Vector2(500,300));
            countdownLabel.color=Color.red;
            countdownLabel.enabled=false;
            BuildRadar(root);BuildReticle(root);
            var panel=ArcadeMenu.Backdrop("Runner Menu",root,.67f);menu=panel.gameObject;
            caption=ArcadeMenu.Label(panel,"Title","PushRunning",font,68,new Vector2(0,230),new Vector2(760,95));
            caption.fontStyle=FontStyles.Bold;
            difficultyMenu=ArcadeMenu.Rect("Difficulty",panel);
            difficultyMenu.sizeDelta=new Vector2(800,300);
            for(int i=0;i<levelButtons.Length;i++){
                var level=(Difficulty)i;
                var choice=GameMenuOptions.Button(difficultyMenu,level.ToString(),font,new Vector2((i-1)*250,112),new Vector2(220,76),DestroyBlocksMenu.levelColors[i],()=>SelectLevel(level));
                choice.GetComponentInChildren<TMP_Text>().color=level==Difficulty.Hard?new Color(1,.18f,.2f):new Color(.035f,.06f,.10f);
                levelButtons[i]=choice;levelAppearance[i]=choice.gameObject.AddComponent<CanvasGroup>();
                DestroyBlocksMenu.StyleLevel(choice,levelAppearance[i],false);
            }
            roundStart=ArcadeMenu.PlayButton(panel,"Play","Start",font,new Vector2(0,-40),Color.white,()=>{
                if(ended)ReplayRunner();else SetPlaying(true);
            });
            actionLabel=roundStart.GetComponentInChildren<TMP_Text>();actionLabel.color=new Color(.06f,.08f,.12f);
            roundStart.interactable=false;startAppearance=roundStart.gameObject.AddComponent<CanvasGroup>();startAppearance.alpha=.32f;
            GameMenuOptions.Button(panel,"Back",font,new Vector2(0,-192),new Vector2(220,72),ArcadeMenu.ButtonBlue,LeaveRunner);
            ControlSettings.Gear(panel,font,false,false,SetMusicVolume,runner:true);
            resultGear=panel.Find("Settings").gameObject;resultGear.SetActive(false);
            var shade=ArcadeMenu.Backdrop("Pause Menu",root,.86f);pauseMenu=shade.gameObject;
            var dialog=ArcadeMenu.Rect("Dialog",shade);dialog.sizeDelta=new Vector2(820,430);
            dialog.gameObject.AddComponent<Image>().color=new Color(.034f,.065f,.12f,1);
            ArcadeMenu.Label(dialog,"Question","Game paused",font,34,new Vector2(0,147),new Vector2(610,96));
            pausedLevel=ArcadeMenu.Label(dialog,"Difficulty","",font,40,new Vector2(0,47),new Vector2(500,65));
            ControlSettings.Gear(shade,font,false,false,SetMusicVolume,dialog,runner:true);
            DestroyBlocksMenu.AddPauseButton(dialog,font,"RePlay",0,new Color(.42f,.17f,.56f),ReplayRunner);
            DestroyBlocksMenu.AddPauseButton(dialog,font,"Exit",230,new Color(.65f,.09f,.13f),LeaveRunner);
            DestroyBlocksMenu.AddPauseButton(dialog,font,"Resume",-230,ArcadeMenu.ButtonBlue,()=>SetPlaying(true));
            pauseMenu.SetActive(false);
        }
        static void RefreshBinding(PlayAction action,TMP_Text label,RawImage icon,ref string displayed)
        {
            string binding=PlayBindings.Value(action);
            if(displayed==binding)return;
            displayed=binding;
            label.text=PlayBindings.Display(binding);
            icon.texture=Resources.Load<Texture2D>(binding.StartsWith("Mouse") || binding.StartsWith("Wheel")?"MouseBinding":"KeyBinding");
        }
        TMP_Text fireHint,jumpHint;
        RawImage fireBindingIcon,bombBindingIcon,jumpBindingIcon;
        string displayedFireBinding,displayedJumpBinding;
        string displayedBombBinding;
        void OnDestroy(){if(routeMesh)Destroy(routeMesh);if(reticleTexture)Destroy(reticleTexture);Shader.SetGlobalFloat("_RunnerSpikeGlow",0);GameMenuOptions.EffectsVolumeChanged-=SetEffectsVolume;foreach(var mat in materials)Destroy(mat);if(magnet)Destroy(magnet);if(cone)Destroy(cone);}
    }
}
