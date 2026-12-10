using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Trois façons de regarder le monde généré :
    ///   Orbite : la caméra tourne lentement autour de l'arène (glisser = tourner, molette/pincer = zoom).
    ///   Marche : première personne avec CharacterController (ZQSD/WASD, souris, Espace = sauter, Maj = courir).
    ///   Vol    : caméra libre (Espace/E monter, Ctrl/C descendre).
    /// Clavier : 1/2/3 ou V pour changer de mode. Clic = capturer la souris (Échap pour la libérer).
    /// Tactile : moitié gauche = joystick, moitié droite = regarder ; bouton « Sauter » dans l'interface.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ViewController : MonoBehaviour
    {
        public enum Mode { Orbite, Marche, Vol }

        public StageGenerator generator;
        public Mode mode = Mode.Orbite;

        [Header("Orbite")]
        public float orbitSpeed = 4f;
        public float orbitDistance = 150f;
        public Vector2 orbitDistanceRange = new Vector2(30f, 320f);

        [Header("Marche")]
        public float walkSpeed = 7f;
        public float sprintSpeed = 13f;
        public float jumpSpeed = 9f;
        public float gravity = 25f;
        public float eyeHeight = 1.65f;

        [Header("Nage")]
        public float swimSpeed = 4.2f;
        public float swimUpSpeed = 3.5f;

        [Header("Vol")]
        public float flySpeed = 22f;
        public float flySprint = 70f;

        [Header("Regard")]
        public float mouseSensitivity = 2.2f;
        public float touchSensitivity = 0.18f;

        // Lus par le HUD pour dessiner le joystick.
        public bool JoyActive => joyId >= 0;
        public Vector2 JoyOrigin { get; private set; }
        public Vector2 JoyCurrent { get; private set; }
        public const float JoyRadius = 90f;
        /// <summary>Vrai quand le joueur nage (le HUD affiche alors Remonter / Plonger).</summary>
        public bool IsSwimming { get; private set; }
        bool underwaterFx;
        Color savedFogColor;
        float savedFogStart, savedFogEnd;
        float wakeTimer;

        float yaw, pitch = 25f, orbitYaw, orbitPitch = 32f;
        float idleTimer = 99f;
        Vector3 orbitTarget;
        CharacterController body;
        float vy;
        bool jumpRequest;
        int joyId = -1, lookId = -1;
        Vector2 joyVec;
        Vector2 lastMouse;
        bool dragging;

        void Awake()
        {
            if (generator == null) generator = FindFirstObjectByType<StageGenerator>();
        }

        void OnEnable() { if (generator != null) generator.Generated += OnGenerated; }
        void OnDisable() { if (generator != null) generator.Generated -= OnGenerated; }

        void OnGenerated()
        {
            var size = generator.Field.Size;
            orbitTarget = new Vector3(0f, generator.GroundHeight(Vector3.zero) + 8f, 0f);
            orbitDistance = Mathf.Clamp(size.x * 0.6f, orbitDistanceRange.x, orbitDistanceRange.y);
            if (mode != Mode.Orbite) Respawn();
        }

        public void SetMode(Mode m)
        {
            if (m == mode) return;
            var prev = mode;
            mode = m;
            if (m == Mode.Orbite) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; DisableBody(); }
            else
            {
                var e = transform.eulerAngles;
                yaw = e.y; pitch = NormalizePitch(e.x);
                if (m == Mode.Marche) Respawn();
                else
                {
                    DisableBody();
                    if (prev == Mode.Orbite) transform.position = orbitTarget + Vector3.up * 25f;
                }
            }
        }

        public void RequestJump() => jumpRequest = true;
        /// <summary>Monter/descendre en vol depuis les boutons tactiles (-1..1).</summary>
        [System.NonSerialized] public float touchUpDown;

        static float NormalizePitch(float x) { x = Mathf.Repeat(x + 180f, 360f) - 180f; return Mathf.Clamp(x, -85f, 85f); }

        void Respawn()
        {
            if (generator == null || generator.Field == null) return;
            var p = generator.GetSpawnPoint();
            EnsureBody();
            body.enabled = false;
            body.transform.position = p + Vector3.up * 0.2f;
            body.enabled = true;
            vy = 0f;
        }

        void EnsureBody()
        {
            if (body != null) { body.gameObject.SetActive(true); return; }
            var go = new GameObject("Joueur");
            body = go.AddComponent<CharacterController>();
            body.height = 1.8f;
            body.radius = 0.4f;
            body.center = new Vector3(0, 0.9f, 0);
            body.slopeLimit = 50f;
            body.stepOffset = 0.6f;
            body.skinWidth = 0.06f;
            go.AddComponent<PlayerPush>();
        }

        void DisableBody() { if (body != null) body.gameObject.SetActive(false); }

        void Update()
        {
            if (generator != null && generator.IsGenerating) return;
            if (generator != null && generator.Field == null) return;

            if (PWInput.Key(KeyCode.Alpha1)) SetMode(Mode.Orbite);
            if (PWInput.Key(KeyCode.Alpha2)) SetMode(Mode.Marche);
            if (PWInput.Key(KeyCode.Alpha3)) SetMode(Mode.Vol);
            if (PWInput.Key(KeyCode.V)) SetMode((Mode)(((int)mode + 1) % 3));

            ReadTouches(out Vector2 touchLook, out float pinch);
            Vector2 look = touchLook * touchSensitivity;

            // Souris : capture au clic dans les modes première personne, glisser en orbite.
            bool overUI = HUD.IsOverUI(Input.mousePosition);
            if (Input.touchCount == 0)
            {
                if (mode != Mode.Orbite)
                {
                    if (Input.GetMouseButtonDown(0) && !overUI) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
                    if (Cursor.lockState == CursorLockMode.Locked) look += PWInput.MouseDelta * mouseSensitivity;
                    else if (Input.GetMouseButton(1)) look += PWInput.MouseDelta * mouseSensitivity;
                }
                else
                {
                    if (Input.GetMouseButtonDown(0) && !overUI) { dragging = true; lastMouse = Input.mousePosition; }
                    if (!Input.GetMouseButton(0)) dragging = false;
                    if (dragging)
                    {
                        Vector2 m = Input.mousePosition;
                        look += (m - lastMouse) * 0.25f;
                        lastMouse = m;
                    }
                    pinch += PWInput.Scroll * 0.1f;
                }
            }

            switch (mode)
            {
                case Mode.Orbite: UpdateOrbit(look, pinch); break;
                case Mode.Marche: UpdateWalk(look); break;
                case Mode.Vol: UpdateFly(look); break;
            }
            if (mode != Mode.Marche) IsSwimming = false;
            UpdateUnderwater();
            jumpRequest = false;
        }

        void ReadTouches(out Vector2 look, out float pinch)
        {
            look = Vector2.zero; pinch = 0f;
            if (Input.touchCount == 0) { joyId = lookId = -1; joyVec = Vector2.zero; return; }

            if (mode == Mode.Orbite)
            {
                if (Input.touchCount == 1)
                {
                    var t = Input.GetTouch(0);
                    if (t.phase == TouchPhase.Moved && !HUD.IsOverUI(t.position)) look = t.deltaPosition * 0.3f;
                }
                else if (Input.touchCount >= 2)
                {
                    var a = Input.GetTouch(0); var b = Input.GetTouch(1);
                    float now = (a.position - b.position).magnitude;
                    float before = ((a.position - a.deltaPosition) - (b.position - b.deltaPosition)).magnitude;
                    pinch = (now - before) / Mathf.Max(200f, Screen.height) * 3f;
                }
                return;
            }

            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began)
                {
                    if (HUD.IsOverUI(t.position)) continue;
                    if (t.position.x < Screen.width * 0.5f && joyId < 0) { joyId = t.fingerId; JoyOrigin = t.position; JoyCurrent = t.position; }
                    else if (lookId < 0) lookId = t.fingerId;
                }
                if (t.fingerId == joyId)
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) { joyId = -1; joyVec = Vector2.zero; }
                    else
                    {
                        JoyCurrent = t.position;
                        joyVec = Vector2.ClampMagnitude((t.position - JoyOrigin) / JoyRadius, 1f);
                    }
                }
                else if (t.fingerId == lookId)
                {
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) lookId = -1;
                    else look += t.deltaPosition;
                }
            }
        }

        void UpdateOrbit(Vector2 look, float pinch)
        {
            if (look.sqrMagnitude > 0.0001f || Mathf.Abs(pinch) > 0.0001f) idleTimer = 0f; else idleTimer += Time.deltaTime;
            orbitYaw += look.x;
            orbitPitch = Mathf.Clamp(orbitPitch - look.y, 8f, 80f);
            if (idleTimer > 3f) orbitYaw += orbitSpeed * Time.deltaTime;
            orbitDistance = Mathf.Clamp(orbitDistance * (1f - pinch), orbitDistanceRange.x, orbitDistanceRange.y);

            var rot = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            var desired = orbitTarget - rot * Vector3.forward * orbitDistance;
            // Ne pas passer sous le relief.
            float g = generator != null ? generator.GroundHeight(desired) + 4f : desired.y;
            desired.y = Mathf.Max(desired.y, g);
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-6f * Time.deltaTime));
            transform.rotation = Quaternion.LookRotation(orbitTarget - transform.position);
        }

        void ApplyLook(Vector2 look)
        {
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        Vector2 MoveInput()
        {
            var m = PWInput.Move + joyVec;
            return m.sqrMagnitude > 1f ? m.normalized : m;
        }

        void UpdateWalk(Vector2 look)
        {
            if (body == null || !body.gameObject.activeSelf) Respawn();
            if (body == null) return;
            ApplyLook(look);

            var m = MoveInput();
            var fwd = Quaternion.Euler(0f, yaw, 0f);
            bool sprint = PWInput.Sprint || joyVec.magnitude > 0.95f;
            Vector3 v = fwd * new Vector3(m.x, 0f, m.y) * (sprint ? sprintSpeed : walkSpeed);

            // Eau : la profondeur à laquelle se trouvent les pieds décide marche / pataugeage / nage.
            Vector3 feet = body.transform.position;
            float surface = WaterWaves.SurfaceAt(feet);
            float sub = surface - feet.y;
            bool wasSwimming = IsSwimming;
            IsSwimming = sub > 1.25f || (wasSwimming && sub > 0.95f);

            if (IsSwimming)
            {
                if (!wasSwimming && vy < -5f) WaterFX.Splash(feet, Mathf.Clamp01(-vy / 18f));
                v = fwd * new Vector3(m.x, 0f, m.y) * swimSpeed * (sprint ? 1.35f : 1f);
                float up = Mathf.Clamp(PWInput.UpDown + touchUpDown + (jumpRequest ? 1f : 0f), -1f, 1f);
                // Flottaison : ramène la tête juste au-dessus de la surface, sauf si l'on plonge ou remonte.
                float targetVy = up != 0f ? up * swimUpSpeed : (surface - 1.45f - feet.y) * 2.5f;
                vy = Mathf.MoveTowards(vy, targetVy, 12f * Time.deltaTime);
                // Sortir de l'eau : un appui sur Sauter près de la surface propulse sur la berge.
                if ((PWInput.JumpDown || jumpRequest) && sub < 1.7f) vy = jumpSpeed * 0.8f;
                wakeTimer -= Time.deltaTime;
                if (wakeTimer <= 0f && new Vector2(v.x, v.z).sqrMagnitude > 1f && sub < 1.9f)
                {
                    WaterFX.Splash(feet + new Vector3(v.x, 0, v.z).normalized * 0.4f, 0.05f);
                    wakeTimer = 0.25f;
                }
            }
            else
            {
                if (sub > 0.3f) v *= 0.7f; // on patauge
                if (body.isGrounded)
                {
                    vy = -2f;
                    if (PWInput.JumpDown || jumpRequest) vy = jumpSpeed;
                }
                else vy -= gravity * Time.deltaTime;
                if (sub > 0f && sub < 0.6f && vy < -8f) WaterFX.Splash(feet, Mathf.Clamp01(-vy / 18f));
            }
            jumpRequest = false;
            v.y = vy;
            body.Move(v * Time.deltaTime);
            if ((body.collisionFlags & CollisionFlags.Above) != 0 && vy > 0) vy = 0;

            if (body.transform.position.y < generator.Field.origin.y - 30f) Respawn();
            transform.position = body.transform.position + Vector3.up * eyeHeight;
        }

        /// <summary>Caméra sous l'eau : brouillard court teinté de la couleur des profondeurs.</summary>
        void UpdateUnderwater()
        {
            bool under = WaterWaves.Active && transform.position.y < WaterWaves.SurfaceAt(transform.position) - 0.05f;
            if (under == underwaterFx) return;
            underwaterFx = under;
            if (under)
            {
                savedFogColor = RenderSettings.fogColor;
                savedFogStart = RenderSettings.fogStartDistance;
                savedFogEnd = RenderSettings.fogEndDistance;
                Color deep = generator != null ? generator.Theme.foliage.waterDeep : new Color(0.1f, 0.3f, 0.45f);
                deep.a = 1f;
                RenderSettings.fogColor = deep;
                RenderSettings.fogStartDistance = 0f;
                RenderSettings.fogEndDistance = 22f;
            }
            else
            {
                RenderSettings.fogColor = savedFogColor;
                RenderSettings.fogStartDistance = savedFogStart;
                RenderSettings.fogEndDistance = savedFogEnd;
            }
        }

        void UpdateFly(Vector2 look)
        {
            ApplyLook(look);
            var m = MoveInput();
            float up = Mathf.Clamp(PWInput.UpDown + touchUpDown, -1f, 1f);
            float speed = PWInput.Sprint ? flySprint : flySpeed;
            Vector3 v = transform.rotation * new Vector3(m.x, 0f, m.y) + Vector3.up * up;
            transform.position += v * speed * Time.deltaTime;
        }
    }
}
