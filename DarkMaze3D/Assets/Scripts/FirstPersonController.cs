using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkMaze
{
    /// <summary>
    /// 一人称の操作。WASD で歩き、マウスで見回す。壁には CharacterController でぶつかる。
    ///   Esc：マウスカーソルを解放　画面クリック：もう一度マウスで見回せるようにする
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] MazeBuilder3D maze;

        [Tooltip("カメラ（頭）。上下の向きと、歩くときの揺れはこちらに付く")]
        [SerializeField] Transform head;

        [Header("移動")]
        [Tooltip("歩く速さ（メートル/秒）。1マス = 2メートル")]
        [SerializeField, Min(0.1f)] float moveSpeed = 3.5f;

        [Header("視点")]
        [Tooltip("マウスの感度（1ピクセル動かしたときに回る角度）")]
        [SerializeField, Min(0.001f)] float mouseSensitivity = 0.1f;

        [Tooltip("ゲームパッドの右スティックで回る速さ（度/秒）")]
        [SerializeField, Min(1f)] float stickLookSpeed = 180f;

        [Tooltip("上下を向ける最大の角度")]
        [SerializeField, Range(10f, 89f)] float maxPitch = 80f;

        [SerializeField] bool invertY;

        [Header("頭の揺れ")]
        [SerializeField, Min(0f)] float bobHeight = 0.04f;

        [Tooltip("1メートル歩くあいだに何回揺れるか")]
        [SerializeField, Min(0f)] float bobPerMeter = 0.9f;

        /// <summary>今いるマス</summary>
        public Vector2Int CurrentCell { get; private set; }

        /// <summary>true の間は操作を受け付けない（ゴール後・時間切れなど）。true にするとカーソルも解放する</summary>
        public bool InputLocked
        {
            get => inputLocked;
            set
            {
                inputLocked = value;
                if (value) SetCursorLocked(false);
            }
        }

        /// <summary>別のマスに入ったときに呼ばれる（アイテム・出口の判定に使う）</summary>
        public event Action<Vector2Int> ArrivedAtCell;

        CharacterController controller;
        AudioSource footstepSource;
        int footstepCount;
        InputAction moveAction, lookAction;
        bool inputLocked;
        float yaw, pitch;
        float headBaseY, bobDistance, bobWeight;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            footstepSource = gameObject.AddComponent<AudioSource>();
            footstepSource.playOnAwake = false;
            footstepSource.spatialBlend = 0f;
        }

        void OnEnable()
        {
            var actions = InputSystem.actions;
            moveAction = actions != null ? actions.FindAction("Player/Move") : null;
            lookAction = actions != null ? actions.FindAction("Player/Look") : null;
            if (moveAction == null || lookAction == null)
                Debug.LogError("[FirstPersonController] Player/Move または Player/Look が見つかりません。", this);
        }

        void OnDisable() => SetCursorLocked(false);

        void Start()
        {
            if (maze == null)
            {
                Debug.LogError("[FirstPersonController] Maze が設定されていません。", this);
                enabled = false;
                return;
            }

            if (head != null) headBaseY = head.localPosition.y;
            WarpTo(maze.StartCell, maze.StartFacing);
            SetCursorLocked(true);
        }

        /// <summary>指定したマスへ瞬間移動する（facing：0=北 1=東 2=南 3=西）</summary>
        public void WarpTo(Vector2Int cell, int facing)
        {
            controller.enabled = false; // CharacterController は有効なままだと位置を直接変えられない
            transform.position = maze.CellToWorld(cell);
            controller.enabled = true;

            yaw = facing * 90f;
            pitch = 0f;
            ApplyRotation();
            CurrentCell = cell;
        }

        void Update()
        {
            UpdateCursor();

            var cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            if (!inputLocked && cursorLocked) Look();

            Move(inputLocked ? Vector2.zero : ReadMove());
            UpdateCell();
        }

        // ---------- 視点 ----------

        void Look()
        {
            if (lookAction == null) return;

            var value = lookAction.ReadValue<Vector2>();
            var device = lookAction.activeControl?.device;
            // マウスは「動いたピクセル数」、スティックは「傾き」なので計算を分ける
            var delta = device is Pointer
                ? value * mouseSensitivity
                : value * (stickLookSpeed * Time.deltaTime);

            yaw += delta.x;
            pitch += invertY ? delta.y : -delta.y;
            pitch = Mathf.Clamp(pitch, -maxPitch, maxPitch);
            ApplyRotation();
        }

        void ApplyRotation()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        // ---------- 移動 ----------

        Vector2 ReadMove() => moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;

        void Move(Vector2 input)
        {
            var dir = transform.right * input.x + transform.forward * input.y;
            dir.y = 0f;
            dir = Vector3.ClampMagnitude(dir, 1f);

            // 坂も段差もないので重力は使わず、水平にだけ動かす
            var before = transform.position;
            controller.Move(dir * (moveSpeed * Time.deltaTime));
            var p = transform.position;

            // 頭の揺れ：実際に進んだ距離に合わせて揺らす（壁に押し付けているときは揺れない）
            var moved = new Vector2(p.x - before.x, p.z - before.z).magnitude;
            var stepBefore = Mathf.FloorToInt(bobDistance * bobPerMeter);
            bobDistance += moved;
            // 頭が一番下に来たとき（＝足をついたとき）に足音を鳴らす
            if (Mathf.FloorToInt(bobDistance * bobPerMeter) != stepBefore) PlayFootstep();
            var walking = moved > 0.0001f;
            bobWeight = Mathf.MoveTowards(bobWeight, walking ? 1f : 0f, Time.deltaTime * 4f);
            if (head != null)
            {
                var hp = head.localPosition;
                hp.y = headBaseY - Mathf.Abs(Mathf.Sin(bobDistance * bobPerMeter * Mathf.PI)) * bobHeight * bobWeight;
                head.localPosition = hp;
            }
        }

        void PlayFootstep()
        {
            footstepCount++;
            // System.Random と区別するため UnityEngine.Random と書く
            footstepSource.pitch = UnityEngine.Random.Range(0.9f, 1.1f);
            footstepSource.PlayOneShot(SoundSettings.Get(Sound.Footstep, footstepCount),
                SoundSettings.Volume(Sound.Footstep) * UnityEngine.Random.Range(0.85f, 1f));
        }

        void UpdateCell()
        {
            var cell = maze.WorldToCell(transform.position);
            if (cell == CurrentCell) return;
            CurrentCell = cell;
            ArrivedAtCell?.Invoke(cell);
        }

        // ---------- マウスカーソル ----------

        void UpdateCursor()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            else if (!inputLocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
