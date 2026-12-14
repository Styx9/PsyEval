using UnityEngine;

namespace PsyEval.Calibration
{
    // Arata controllerele (OVRControllerPrefab, din Meta SDK) doar cand pacientul are ceva de apasat:
    // cat timp panoul e pe ecran sau cand cere scenariul. In rest sunt ascunse, ca sa nu strice atmosfera.
    // Butoanele merg la fel si cand controllerele nu se vad.
    public class ControllerVisibility : MonoBehaviour
    {
        public CalibrationRoom panel;
        public GameObject leftController;
        public GameObject rightController;

        // pus de scenariu cand asteapta tragaciul fara panou (ex. trimiterea e-mailului la birou)
        [HideInInspector] public bool neededByScenario;

        const float HideDelay = 0.3f; // intre doua intrebari panoul dispare o clipa; asa controllerele nu clipesc
        float lastNeeded = -1f;

        void Update()
        {
            if (neededByScenario || panel.IsVisible())
                lastNeeded = Time.time;

            bool visible = lastNeeded >= 0f && Time.time - lastNeeded < HideDelay;
            leftController.SetActive(visible);
            rightController.SetActive(visible);
        }
    }
}
