using System.Collections;
using PsyEval.Calibration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PsyEval.Menu
{
    // Scena de start: se alege ce urmeaza (calibrarea, liftul sau biroul), pe acelasi panou ca la intrebari.
    public class MainMenu : MonoBehaviour
    {
        public CalibrationRoom panel;

        public const string ChoiceKey = "MENIU-ALEGERE";
        public const string ChoiceQuestion = "Cu ce doriți să începeți?";
        public static readonly string[] ChoiceOptions = { "Camera de calibrare", "Liftul", "Biroul" };

        // scenele, in aceeasi ordine ca variantele de mai sus (trebuie sa fie si in Build Profiles)
        static readonly string[] SceneNames = { "Calibrare", "Lift", "Birou" };

        IEnumerator Start()
        {
            while (!panel.IsReady()) yield return null;
            yield return new WaitForSeconds(0.8f); // panoul se aseaza in fata pacientului

            panel.BeginExternalSession();
            yield return panel.AskChoice(ChoiceKey, ChoiceQuestion, ChoiceOptions, 0);

            int choice = panel.Result.choices[0].choice; // de la 1
            SceneManager.LoadScene(SceneNames[choice - 1]);
        }
    }
}
