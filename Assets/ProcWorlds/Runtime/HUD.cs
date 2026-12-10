using System.Collections.Generic;
using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Interface minimale (IMGUI, aucun asset requis) : choix du biome, nouvelle graine, mode de vue,
    /// statistiques, écran de chargement, et commandes tactiles pour téléphone.
    /// S'agrandit automatiquement sur les petits écrans haute densité.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        public StageGenerator generator;
        public ViewController view;
        public bool showHelp = true;

        static readonly List<Rect> blocked = new List<Rect>();
        float scale = 1f;
        GUIStyle box, btn, btnOn, label, small, big;
        Texture2D bg, bgOn, bgBtn, circle;
        bool touchUI;
        float fps, fpsT;
        int frames;
        bool panelOpen;
        static void ClearErrors() { lock (errors) errors.Clear(); }
        static readonly List<string> errors = new List<string>();

        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }
        static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (msg.Length > 220) msg = msg.Substring(0, 220) + "…";
            lock (errors) { errors.Add(msg); if (errors.Count > 4) errors.RemoveAt(0); }
        }

        /// <summary>Affiche les dernières erreurs à l'écran (capture d'écran = diagnostic sans console).</summary>
        void DrawErrors(float W, float H)
        {
            string txt;
            lock (errors) { if (errors.Count == 0) return; txt = string.Join("\n", errors); }
            var st = new GUIStyle(small) { wordWrap = true };
            st.normal.textColor = new Color(1f, 0.55f, 0.5f);
            float h = st.CalcHeight(new GUIContent(txt), W - 32) + 12;
            var r = new Rect(8, H * 0.5f - h * 0.5f, W - 16, h);
            GUI.DrawTexture(r, bg);
            GUI.Label(new Rect(r.x + 8, r.y + 6, r.width - 16, h), txt, st);
        }

        /// <summary>Position écran (origine en bas à gauche, comme Input.mousePosition) au-dessus d'un élément d'interface ?</summary>
        public static bool IsOverUI(Vector2 screenPos)
        {
            var p = new Vector2(screenPos.x, Screen.height - screenPos.y);
            for (int i = 0; i < blocked.Count; i++) if (blocked[i].Contains(p)) return true;
            return false;
        }

        void Awake()
        {
            if (generator == null) generator = FindFirstObjectByType<StageGenerator>();
            if (view == null) view = FindFirstObjectByType<ViewController>();
            touchUI = Input.touchSupported || Application.isMobilePlatform;
            panelOpen = !touchUI;
        }

        void Update()
        {
            frames++; fpsT += Time.unscaledDeltaTime;
            if (fpsT >= 0.5f) { fps = frames / fpsT; frames = 0; fpsT = 0f; }
            if (Input.touchCount > 0) touchUI = true;
            if (generator != null && !generator.IsGenerating)
            {
                if (PWInput.Key(KeyCode.G)) generator.NewSeed();
                if (PWInput.Key(KeyCode.T)) generator.SetTheme((generator.themeIndex + 1) % generator.themes.Length);
                if (PWInput.Key(KeyCode.H)) showHelp = !showHelp;
            }
        }

        static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply();
            return t;
        }

        static Texture2D Circle(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            float r = n * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude;
                float a = Mathf.Clamp01(r - d) * (d > r - 4f ? 0.9f : 0.25f);
                t.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            t.Apply();
            return t;
        }

        void Styles()
        {
            if (box != null) return;
            bg = Tex(new Color(0.05f, 0.06f, 0.09f, 0.72f));
            bgBtn = Tex(new Color(0.16f, 0.18f, 0.24f, 0.9f));
            bgOn = Tex(new Color(0.95f, 0.55f, 0.2f, 0.95f));
            circle = Circle(128);
            box = new GUIStyle { normal = { background = bg }, padding = new RectOffset(10, 10, 8, 8) };
            btn = new GUIStyle(GUI.skin.button) { fontSize = 14, fixedHeight = 34, margin = new RectOffset(3, 3, 3, 3) };
            btn.normal.background = bgBtn; btn.hover.background = bgBtn; btn.active.background = bgOn;
            btn.normal.textColor = btn.hover.textColor = Color.white;
            btnOn = new GUIStyle(btn) { fontStyle = FontStyle.Bold };
            btnOn.normal.background = btnOn.hover.background = bgOn;
            btnOn.normal.textColor = btnOn.hover.textColor = new Color(0.1f, 0.07f, 0.05f);
            label = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            label.normal.textColor = Color.white;
            small = new GUIStyle(label) { fontSize = 12 };
            small.normal.textColor = new Color(1, 1, 1, 0.75f);
            big = new GUIStyle(label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }

        Rect Block(Rect r)
        {
            blocked.Add(new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale));
            return r;
        }

        void OnGUI()
        {
            if (generator == null) return;
            Styles();
            if (Event.current.type == EventType.Layout) blocked.Clear();

            float minSide = Mathf.Min(Screen.width, Screen.height);
            scale = Mathf.Clamp(minSide / (touchUI ? 480f : 720f), 1f, 4f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float W = Screen.width / scale, H = Screen.height / scale;

            if (generator.IsGenerating || generator.Field == null)
            {
                GUI.DrawTexture(new Rect(0, 0, W, H), bg);
                string s = string.IsNullOrEmpty(generator.Status) ? "Préparation…" : generator.Status;
                GUI.Label(new Rect(0, H * 0.4f, W, 40), "ProcWorlds", big);
                GUI.Label(new Rect(20, H * 0.4f + 46, W - 40, 60), s, new GUIStyle(label) { alignment = TextAnchor.UpperCenter });
                DrawErrors(W, H * 1.5f);
                return;
            }

            // Barre du haut : bouton du panneau + modes de vue (tient sur un téléphone en portrait).
            var themes = generator.themes;
            float pw = Mathf.Min(W - 16f, 360f);
            var bar = Block(new Rect(8, 8, pw, 44));
            GUI.DrawTexture(bar, bg);
            float bw = (pw - 14) / 4f;
            if (GUI.Button(new Rect(bar.x + 4, bar.y + 5, bw, 34), panelOpen ? "Fermer" : "Mondes", panelOpen ? btnOn : btn)) panelOpen = !panelOpen;
            if (view != null)
            {
                string[] names = { "Orbite", "Marche", "Vol" };
                for (int i = 0; i < 3; i++)
                {
                    bool on = (int)view.mode == i;
                    if (GUI.Button(new Rect(bar.x + 6 + (i + 1) * (bw + 1.3f), bar.y + 5, bw, 34), names[i], on ? btnOn : btn))
                        view.SetMode((ViewController.Mode)i);
                }
            }

            if (panelOpen)
            {
                GUILayout.BeginArea(new Rect(8, 56, pw, H - 64));
                GUILayout.BeginVertical(box);
                int perRow = pw < 330f ? 2 : 3;
                for (int i = 0; i < themes.Length; i += perRow)
                {
                    GUILayout.BeginHorizontal();
                    for (int j = i; j < Mathf.Min(themes.Length, i + perRow); j++)
                        if (GUILayout.Button(themes[j].displayName, j == generator.themeIndex ? btnOn : btn)) { ClearErrors(); generator.SetTheme(j); }
                    GUILayout.EndHorizontal();
                }
                if (GUILayout.Button("Nouvelle graine", btn)) { ClearErrors(); generator.NewSeed(); }
                GUILayout.Label(generator.LastStats + $" · {fps:0} img/s", small);
                GUILayout.EndVertical();
                if (Event.current.type == EventType.Repaint)
                {
                    var last = GUILayoutUtility.GetLastRect();
                    blocked.Add(new Rect(8 * scale, 56 * scale, pw * scale, (last.yMax + 2) * scale));
                }
                GUILayout.EndArea();
            }
            else
            {
                var st = new GUIStyle(small) { alignment = TextAnchor.UpperLeft };
                GUI.Label(new Rect(12, 56, pw, 20), generator.Theme.displayName + $" · graine {generator.seed} · {fps:0} img/s", st);
            }

            if (view != null)
            {
                if (touchUI) TouchControls(W, H);
                else if (showHelp) Help(W, H);
            }
            DrawErrors(W, H);
        }

        /// <summary>Un doigt (ou la souris) appuie-t-il dans ce rectangle (coordonnées GUI non mises à l'échelle) ?</summary>
        bool Held(Rect r)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                if (r.Contains(new Vector2(t.position.x, Screen.height - t.position.y) / scale)) return true;
            }
            if (Input.touchCount == 0 && Input.GetMouseButton(0))
                return r.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / scale);
            return false;
        }

        void Help(float W, float H)
        {
            string txt = view.mode == ViewController.Mode.Orbite
                ? "Glisser : tourner · Molette : zoom · 2 = marcher · 3 = voler · T : biome suivant · G : nouvelle graine · H : masquer"
                : view.mode == ViewController.Mode.Marche
                    ? "Clic : capturer la souris (Échap pour libérer) · ZQSD/WASD · Maj : courir · Espace : sauter · 1 = orbite · 3 = voler"
                    : "Clic : capturer la souris · ZQSD/WASD · Espace/E : monter · Ctrl/C : descendre · Maj : vite · 1 = orbite · 2 = marcher";
            var r = new Rect(8, H - 34, W - 16, 26);
            GUI.DrawTexture(r, bg);
            GUI.Label(new Rect(r.x + 8, r.y + 5, r.width - 16, 20), txt, small);
        }

        void TouchControls(float W, float H)
        {
            if (view.mode == ViewController.Mode.Orbite)
            {
                GUI.Label(new Rect(8, H - 26, W - 16, 22), "1 doigt : tourner · 2 doigts : zoom · « Marche » pour explorer à pied", small);
                return;
            }
            if (view.JoyActive)
            {
                float R = ViewController.JoyRadius / scale;
                Vector2 o = new Vector2(view.JoyOrigin.x, Screen.height - view.JoyOrigin.y) / scale;
                Vector2 c = new Vector2(view.JoyCurrent.x, Screen.height - view.JoyCurrent.y) / scale;
                c = o + Vector2.ClampMagnitude(c - o, R);
                GUI.DrawTexture(new Rect(o.x - R, o.y - R, 2 * R, 2 * R), circle);
                GUI.DrawTexture(new Rect(c.x - R * 0.4f, c.y - R * 0.4f, R * 0.8f, R * 0.8f), circle);
            }
            else GUI.Label(new Rect(16, H - 30, W * 0.45f, 22), "◀ glisser ici pour avancer", small);

            float s = 74f;
            if (view.mode == ViewController.Mode.Marche && view.IsSwimming)
            {
                var up = Block(new Rect(W - s - 18, H - 2 * s - 26, s, s));
                var dn = Block(new Rect(W - s - 18, H - s - 18, s, s));
                bool u = Held(up), d = Held(dn);
                GUI.Box(up, "Remonter", u ? btnOn : btn);
                GUI.Box(dn, "Plonger", d ? btnOn : btn);
                view.touchUpDown = (u ? 1f : 0f) - (d ? 1f : 0f);
            }
            else if (view.mode == ViewController.Mode.Marche)
            {
                view.touchUpDown = 0f;
                var r = Block(new Rect(W - s - 18, H - s - 18, s, s));
                GUI.Box(r, "Sauter", Held(r) ? btnOn : btn);
                if (Held(r)) view.RequestJump();
            }
            else
            {
                var up = Block(new Rect(W - s - 18, H - 2 * s - 26, s, s));
                var dn = Block(new Rect(W - s - 18, H - s - 18, s, s));
                bool u = Held(up), d = Held(dn);
                GUI.Box(up, "Monter", u ? btnOn : btn);
                GUI.Box(dn, "Descendre", d ? btnOn : btn);
                view.touchUpDown = (u ? 1f : 0f) - (d ? 1f : 0f);
            }
        }
    }
}
