using UnityEngine;

namespace PsyEval.Office
{
    // Sunete de birou generate din cod (greybox), la fel ca LiftSounds.
    // Fiecare camp AudioClip din OfficeScenario, daca e completat, are prioritate fata de varianta generata.
    public static class OfficeSounds
    {
        const int Rate = 44100;

        // Cineva tasteaza: clicuri scurte, in rafale, cu mici pauze. Bucla de 6 s.
        public static AudioClip Typing()
        {
            var rng = new System.Random(8);
            const float seconds = 6f;
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];

            float time = 0.1f;
            while (time < seconds - 0.1f)
            {
                AddClick(data, time, rng);
                // de obicei 0.08 - 0.2 s intre taste, uneori o pauza mai lunga (s-a oprit sa citeasca)
                time += rng.NextDouble() < 0.06 ? 0.5f + (float)rng.NextDouble() * 0.6f
                                                 : 0.08f + (float)rng.NextDouble() * 0.12f;
            }
            return FromData("Typing", data);
        }

        // un clic de tasta: un "tac" scurt si ascutit + o bufnitura mica
        static void AddClick(float[] data, float start, System.Random rng)
        {
            float pitch = 2600f + (float)rng.NextDouble() * 1400f;
            float loudness = 0.35f + (float)rng.NextDouble() * 0.25f;
            int first = (int)(start * Rate);
            int length = (int)(0.035f * Rate);
            for (int k = 0; k < length && first + k < data.Length; k++)
            {
                float x = (float)k / Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float tick = (noise * 0.6f + Mathf.Sin(2f * Mathf.PI * pitch * x) * 0.4f) * Mathf.Exp(-x * 400f);
                float thud = Mathf.Sin(2f * Mathf.PI * 180f * x) * Mathf.Exp(-x * 120f) * 0.4f;
                data[first + k] += (tick + thud) * loudness;
            }
        }

        // Telefonul de birou: doua "triluri" electronice. ~1.6 s.
        public static AudioClip PhoneRing()
        {
            return Build("PhoneRing", 1.6f, (t, i) =>
            {
                bool ringing = t < 0.6f || (t > 0.85f && t < 1.45f);
                if (!ringing) return 0f;
                // tonul sare intre 1000 si 1300 Hz de 16 ori pe secunda
                float freq = Mathf.Sin(2f * Mathf.PI * 16f * t) > 0f ? 1000f : 1300f;
                return Mathf.Sin(2f * Mathf.PI * freq * t) * 0.3f;
            });
        }

        // Notificarea "mesaj trimis": doua note scurte, urcatoare.
        public static AudioClip MailSent()
        {
            return Build("MailSent", 0.7f, (t, i) => Note(t, 0f, 880f) * 0.35f + Note(t, 0.12f, 1318f) * 0.35f);
        }

        // Un pas apasat pe mocheta/gresie: bufnitura grava + un "tac" scurt de toc.
        public static AudioClip Footstep()
        {
            var rng = new System.Random(4);
            return Build("Footstep", 0.25f, (t, i) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float thump = Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 30f) * 0.6f;
                float heel = noise * Mathf.Exp(-t * 120f) * 0.35f;
                return thump + heel;
            });
        }

        // Palma trantita pe birou: o bufnitura puternica de lemn, cu un mic ecou in birou.
        public static AudioClip DeskBang()
        {
            var rng = new System.Random(12);
            float low = 0f;
            return Build("DeskBang", 1.2f, (t, i) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.2f; // zgomot "infundat", ca lemnul
                float hit = (low * 1.4f + Mathf.Sin(2f * Mathf.PI * 70f * t) * 0.8f) * Mathf.Exp(-t * 14f);
                float wood = Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-t * 22f) * 0.4f;
                float echo = t > 0.12f ? low * Mathf.Exp(-(t - 0.12f) * 9f) * 0.25f : 0f;
                return hit + wood + echo;
            });
        }

        // Un dosar trantit pe birou: o palmă de carton, mai ascutita si mai scurta decat palma pe birou.
        public static AudioClip FolderSlam()
        {
            var rng = new System.Random(21);
            float low = 0f;
            return Build("FolderSlam", 0.8f, (t, i) =>
            {
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.45f;
                float slap = (noise * 0.7f + low * 0.9f) * Mathf.Exp(-t * 45f);    // "plici" de carton si hartie
                float desk = Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-t * 25f) * 0.6f; // biroul rasuna putin
                float echo = t > 0.1f ? low * Mathf.Exp(-(t - 0.1f) * 12f) * 0.15f : 0f;
                return slap + desk + echo;
            });
        }

        static float Note(float t, float start, float freq)
        {
            if (t < start) return 0f;
            float x = t - start;
            return Mathf.Sin(2f * Mathf.PI * freq * x) * Mathf.Exp(-x * 9f) * Mathf.Min(1f, x / 0.005f);
        }

        static AudioClip Build(string name, float seconds, System.Func<float, int, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
                data[i] = sample((float)i / Rate, i);
            return FromData(name, data);
        }

        static AudioClip FromData(string name, float[] data)
        {
            for (int i = 0; i < data.Length; i++)
                data[i] = Mathf.Clamp(data[i], -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
