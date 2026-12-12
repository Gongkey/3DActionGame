using UnityEngine;
namespace NeonArcade
{
    public enum GravityDirection { Down, Up, Left, Right, Forward, Back }
    public sealed class GravityManager : MonoBehaviour
    {
        [Min(.1f)] public float normal = 9.81f;
        [Min(.1f)] public float interval = 26f;
        public GravityDirection Direction { get; private set; } = GravityDirection.Down;
        public int State => (int)Direction;
        public float rampDuration=2f;
        float changedAt=-100;
        public float Strength => normal*Mathf.Clamp01((Time.time-changedAt)/Mathf.Max(.01f,rampDuration));
        Vector3 down=Vector3.down;
        public Vector3 Down => down;
        public Vector3 SurfaceUp => -Directions[(int)Direction];
        public float TransitionProgress {get;private set;}
        public Vector3 Up => -Down;
        public Vector3 Acceleration => Down * Strength;
        public string Label => Labels[(int)Direction];
        public float NextChange { get; private set; }
        public GravityDirection PlannedDirection { get; private set; }
        public bool IsWarning { get; private set; }
        static readonly Vector3[] Directions = { Vector3.down, Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        static readonly string[] Labels = { "DOWN (-Y)", "UP (+Y)", "LEFT (-X)", "RIGHT (+X)", "FORWARD (+Z)", "BACK (-Z)" };
        internal void StartTunnel(float period)
        {
            interval=NextChange=period;
            Plan();
        }
        void Plan()
        {
            var choices=new System.Collections.Generic.List<GravityDirection>();
            for(int i=0;i<4;i++) if(Mathf.Abs(Vector3.Dot(Down,Directions[i]))<.5f) choices.Add((GravityDirection)i);
            PlannedDirection=choices[Random.Range(0,choices.Count)];
        }
        public void SetDirection(GravityDirection direction)
        {
            if(Direction!=direction){Direction=direction;changedAt=Time.time;}
            down=Directions[(int)direction];TransitionProgress=0;
        }
        public void Tick(float elapsed)
        {
            // 마지막 3초 동안 현재 면에서 예정된 면까지 중력 벡터를 회전한다.
            while (elapsed >= NextChange)
            {
                SetDirection(PlannedDirection);
                NextChange += interval;
                Plan();
            }
            IsWarning=elapsed>=NextChange-3;
            TransitionProgress=IsWarning?Mathf.Clamp01((elapsed-(NextChange-3))/3):0;
            down=Vector3.Slerp(Directions[(int)Direction],Directions[(int)PlannedDirection],Mathf.SmoothStep(0,1,TransitionProgress)).normalized;
        }
    }
}
