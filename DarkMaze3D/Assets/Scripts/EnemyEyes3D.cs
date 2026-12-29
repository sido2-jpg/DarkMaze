using UnityEngine;

namespace DarkMaze
{
    /// <summary>
    /// 暗闇にいる敵の目。プレイヤーが近づくと光り、ときどきまばたきする。
    /// いつもプレイヤーの方を向く。
    /// </summary>
    public class EnemyEyes3D : MonoBehaviour
    {
        [Tooltip("この距離（マス）より近づくと光り始める")]
        [SerializeField, Min(0f)] float glowStartCells = 3f;

        [Tooltip("この距離（マス）で一番強く光る")]
        [SerializeField, Min(0f)] float glowFullCells = 1.5f;

        [SerializeField, ColorUsage(false, true)] Color eyeColor = new Color(4f, 0.15f, 0.1f);

        [SerializeField] Renderer[] eyes;
        [SerializeField] float cellSize = 2f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        Transform target;
        float nextBlinkTime;
        float blinkEndTime;
        Vector3[] eyeScales;

        public void Setup(Renderer[] eyeRenderers, Color color, float size)
        {
            eyes = eyeRenderers;
            eyeColor = color;
            cellSize = size;
            CacheScales();
        }

        void Start()
        {
            block = new MaterialPropertyBlock();
            if (eyeScales == null) CacheScales();
            ScheduleBlink();
        }

        void Update()
        {
            if (target == null)
            {
                var cam = Camera.main;
                if (cam == null) return;
                target = cam.transform;
            }

            // プレイヤーの方を向く（水平方向だけ）
            var toTarget = target.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(-toTarget); // 目の正面（-Z）をプレイヤーへ

            var distanceCells = toTarget.magnitude / cellSize;
            var glow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(glowStartCells, glowFullCells, distanceCells));

            // まばたき
            if (Time.time >= nextBlinkTime)
            {
                blinkEndTime = Time.time + 0.12f;
                ScheduleBlink();
            }
            var blinking = Time.time < blinkEndTime;

            block.SetColor(BaseColorId, eyeColor * glow);
            for (var i = 0; i < eyes.Length; i++)
            {
                if (eyes[i] == null) continue;
                eyes[i].SetPropertyBlock(block);
                var s = eyeScales[i];
                eyes[i].transform.localScale = blinking ? new Vector3(s.x, s.y * 0.1f, s.z) : s;
            }
        }

        void ScheduleBlink() => nextBlinkTime = Time.time + Random.Range(2.5f, 6f);

        void CacheScales()
        {
            if (eyes == null) return;
            eyeScales = new Vector3[eyes.Length];
            for (var i = 0; i < eyes.Length; i++)
                eyeScales[i] = eyes[i] != null ? eyes[i].transform.localScale : Vector3.one;
        }
    }
}
