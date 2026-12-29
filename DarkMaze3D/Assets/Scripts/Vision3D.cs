using UnityEngine;

namespace DarkMaze
{
    /// <summary>
    /// 3D版の視界。霧（Fog）と手元のライトで「何マス先まで見えるか」を決める。
    /// 通常は3マス。BoostVision() で一定時間だけ広がる。
    /// </summary>
    [DisallowMultipleComponent]
    public class Vision3D : MonoBehaviour
    {
        [SerializeField] MazeBuilder3D maze;

        [Tooltip("プレイヤーが持っているライト（Point Light）")]
        [SerializeField] Light visionLight;

        [Header("視界の広さ（マス）")]
        [SerializeField, Min(0.5f)] float baseRadiusCells = 3f;

        [Tooltip("見える距離 = (マス数 + この値) × マスの幅")]
        [SerializeField, Min(0f)] float edgePadding = 0.5f;

        [Tooltip("霧がかかり始める位置（見える距離に対する割合）")]
        [SerializeField, Range(0f, 0.95f)] float fogStartRatio = 0.45f;

        [Tooltip("視界が広がる・狭まる速さ（マス/秒）。0なら一瞬")]
        [SerializeField, Min(0f)] float radiusChangeSpeed = 6f;

        [Header("ライト")]
        [SerializeField, Min(0f)] float lightIntensity = 3f;

        [Tooltip("ライトが届く距離 = 見える距離 × この値")]
        [SerializeField, Min(0.5f)] float lightRangeMultiplier = 1.2f;

        public float CurrentRadiusCells { get; private set; }

        public float BoostRemaining => boostActive ? Mathf.Max(0f, boostEndTime - Time.time) : 0f;

        bool boostActive;
        float boostRadiusCells;
        float boostEndTime;

        float CellSize => maze != null ? maze.CellSize : 2f;
        float TargetRadius => boostActive ? Mathf.Max(baseRadiusCells, boostRadiusCells) : baseRadiusCells;

        void Awake()
        {
            CurrentRadiusCells = baseRadiusCells;
            Apply();
        }

        void Update()
        {
            // 終わった効果を消して、残っている中で一番広いものを使う
            boosts.RemoveAll(b => Time.time >= b.endTime);
            boostActive = boosts.Count > 0;
            boostRadiusCells = 0f;
            boostEndTime = 0f;
            foreach (var b in boosts)
            {
                boostRadiusCells = Mathf.Max(boostRadiusCells, b.radius);
                boostEndTime = Mathf.Max(boostEndTime, b.endTime);
            }

            CurrentRadiusCells = radiusChangeSpeed > 0f
                ? Mathf.MoveTowards(CurrentRadiusCells, TargetRadius, radiusChangeSpeed * Time.deltaTime)
                : TargetRadius;

            Apply();
        }

        /// <summary>
        /// 一定時間だけ視界を広げる。複数の効果は重ねられる（一番広いものが効く）。
        /// instant = true なら、ゆっくりではなく一瞬で広がる（終わるときはゆっくり戻る）。
        /// </summary>
        public void BoostVision(float radiusCells, float duration, bool instant = false)
        {
            boosts.Add((radiusCells, Time.time + duration));
            boostActive = true;
            boostEndTime = Mathf.Max(boostEndTime, Time.time + duration);
            if (instant)
            {
                CurrentRadiusCells = Mathf.Max(CurrentRadiusCells, radiusCells);
                Apply();
            }
        }

        readonly System.Collections.Generic.List<(float radius, float endTime)> boosts = new();

        [ContextMenu("テスト：5秒間だけ7マスにする")]
        void TestBoost() => BoostVision(7f, 5f);

        void Apply()
        {
            var distance = (CurrentRadiusCells + edgePadding) * CellSize;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogStartDistance = distance * fogStartRatio;
            RenderSettings.fogEndDistance = distance;

            if (visionLight != null)
            {
                visionLight.range = distance * lightRangeMultiplier;
                visionLight.intensity = lightIntensity;
            }
        }
    }
}
