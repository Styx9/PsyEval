using UnityEngine;
using UnityEngine.SceneManagement;

namespace PsyEval.Menu
{
    // Iesirea din orice scena spre meniu: se tine apasat butonul de meniu de pe controllerul stang
    // (sau Escape pe PC). Scenariile o folosesc si ele la final, prin ReturnToMenu.Load().
    public class ReturnToMenu : MonoBehaviour
    {
        public float holdSeconds = 1.5f; // tinut apasat, ca sa nu iasa din greseala

        float held;

        void Update()
        {
            bool pressed = OVRInput.Get(OVRInput.Button.Start, OVRInput.Controller.LTouch) || Input.GetKey(KeyCode.Escape);
            held = pressed ? held + Time.deltaTime : 0f;
            if (held >= holdSeconds) Load();
        }

        public static void Load()
        {
            // daca iesim in timp ce controllerele vibreaza (in lift), le oprim
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
            SceneManager.LoadScene("Meniu");
        }
    }
}
