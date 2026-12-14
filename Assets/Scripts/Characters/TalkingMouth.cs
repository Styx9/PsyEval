using UnityEngine;

namespace PsyEval.Characters
{
    // Misca gura unui personaj cat timp vorbeste. Nu urmareste cuvintele: la fiecare fractiune de secunda
    // alege la intamplare cat de deschisa si cat de rotunda e gura, iar in pauzele dintre propozitii o inchide.
    // Se pune pe personaj din scenariu, cu TalkingMouth.Add(...).
    public class TalkingMouth : MonoBehaviour
    {
        const string LipShape = "BuzeRotunde"; // forma buzelor facuta in Blender
        const float MinAngle = 1.5f;           // cate grade se deschide gura cel putin / cel mult
        const float MaxAngle = 6.5f;
        const float Speed = 14f;               // cat de repede trece dintr-o pozitie in alta
        const float SilenceLevel = 0.015f;     // sub volumul asta e pauza

        AudioSource voice;
        Transform jaw;
        Quaternion closed;  // rotatia maxilarului cu gura inchisa
        Vector3 hinge;      // axa in jurul careia se deschide (de la o ureche la alta)
        SkinnedMeshRenderer face;
        int lipShape;

        float angle, targetAngle;
        float round, targetRound;  // 0 = buze normale, 100 = rotunjite ca la "o"
        float nextChange;
        readonly float[] samples = new float[512];

        public static void Add(Transform character, AudioSource voice)
        {
            foreach (Transform bone in character.GetComponentsInChildren<Transform>())
            {
                if (bone.name != "Jaw") continue;
                TalkingMouth mouth = character.gameObject.AddComponent<TalkingMouth>();
                mouth.voice = voice;
                mouth.jaw = bone;
                mouth.closed = bone.localRotation;
                mouth.hinge = bone.parent.InverseTransformDirection(character.right);
                mouth.face = character.GetComponentInChildren<SkinnedMeshRenderer>();
                mouth.lipShape = mouth.face.sharedMesh.GetBlendShapeIndex(LipShape);
                return;
            }
        }

        // LateUpdate = dupa ce animatia a asezat capul in cadrul acesta
        void LateUpdate()
        {
            if (!IsSpeaking())
            {
                targetAngle = 0f;
                targetRound = 0f;
                nextChange = 0f;
            }
            else if (Time.time >= nextChange)
            {
                targetAngle = Random.Range(MinAngle, MaxAngle);
                targetRound = Random.Range(0f, 80f);
                nextChange = Time.time + Random.Range(0.1f, 0.2f);
            }

            angle = Mathf.Lerp(angle, targetAngle, Speed * Time.deltaTime);
            round = Mathf.Lerp(round, targetRound, Speed * Time.deltaTime);

            jaw.localRotation = Quaternion.AngleAxis(-angle, hinge) * closed;
            if (lipShape >= 0) face.SetBlendShapeWeight(lipShape, round);
        }

        // se aude ceva chiar acum sau e o pauza intre propozitii?
        bool IsSpeaking()
        {
            if (!voice.isPlaying) return false;

            AudioClip clip = voice.clip;
            int position = Mathf.Min(voice.timeSamples, clip.samples - samples.Length);
            if (position < 0 || !clip.GetData(samples, position)) return false;

            foreach (float sample in samples)
                if (Mathf.Abs(sample) > SilenceLevel) return true;
            return false;
        }
    }
}
