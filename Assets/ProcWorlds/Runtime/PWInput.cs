using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Entrées clavier/souris via l'ancien Input Manager (fonctionne partout, y compris WebGL).
    /// ZQSD (AZERTY) et WASD (QWERTY) sont acceptés tous les deux. Le tactile est géré par ViewController.
    /// </summary>
    public static class PWInput
    {
        static bool P(KeyCode k) => Input.GetKey(k);

        public static Vector2 Move
        {
            get
            {
                float x = (P(KeyCode.D) || P(KeyCode.RightArrow) ? 1 : 0) - (P(KeyCode.A) || P(KeyCode.Q) || P(KeyCode.LeftArrow) ? 1 : 0);
                float y = (P(KeyCode.W) || P(KeyCode.Z) || P(KeyCode.UpArrow) ? 1 : 0) - (P(KeyCode.S) || P(KeyCode.DownArrow) ? 1 : 0);
                var v = new Vector2(x, y);
                return v.sqrMagnitude > 1f ? v.normalized : v;
            }
        }
        public static bool Sprint => P(KeyCode.LeftShift) || P(KeyCode.RightShift);
        public static bool JumpDown => Input.GetKeyDown(KeyCode.Space);
        public static float UpDown => (P(KeyCode.Space) || P(KeyCode.E) ? 1 : 0) - (P(KeyCode.LeftControl) || P(KeyCode.C) ? 1 : 0);
        public static Vector2 MouseDelta => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        public static float Scroll => Input.mouseScrollDelta.y;
        public static bool Key(KeyCode k) => Input.GetKeyDown(k);
    }
}
