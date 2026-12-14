using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using PsyEval.Lift;
using PsyEval.Menu;
using PsyEval.Office;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PsyEval.Calibration.EditorTools
{
    // Genereaza vocea naratorului pentru scena deschisa, cu Piper (text-to-speech offline, voce romaneasca).
    // Piper se descarca o data cu Tools/setup_piper.ps1.
    static class NarrationGenerator
    {
        const string PiperExe = "Tools/piper/piper/piper.exe";
        const string VoiceModel = "Tools/piper/ro_RO-mihai-medium.onnx";

        // length_scale > 1 = vorbeste mai rar, sentence_silence = pauza dupa fiecare propozitie,
        // noise_scale / noise_w = cat de variata e intonatia si ritmul
        const string CalmVoice = "--length_scale 1.12 --sentence_silence 0.35";
        const string PanickedVoice = "--length_scale 0.88 --noise_scale 0.9 --noise_w 1.0 --sentence_silence 0.15";
        const string AngryVoice = "--length_scale 0.92 --noise_scale 0.8 --noise_w 0.9 --sentence_silence 0.25";

        [MenuItem("PsyEval/Generează vocea pentru scena deschisă (Piper TTS)")]
        static void Generate()
        {
            string projectFolder = Path.GetDirectoryName(Application.dataPath);
            string exe = Path.Combine(projectFolder, PiperExe);
            string model = Path.Combine(projectFolder, VoiceModel);
            if (!File.Exists(exe) || !File.Exists(model))
            {
                EditorUtility.DisplayDialog("Piper lipsește", "Rulați o dată Tools/setup_piper.ps1 din folderul proiectului.", "OK");
                return;
            }

            // adunam toate textele din scena: id -> text
            var lines = new Dictionary<string, string>();
            var panickedLines = new Dictionary<string, string>(); // citite cu vocea agitata
            var angryLines = new Dictionary<string, string>();    // citite cu vocea nervoasa (seful)

            CalibrationRoom room = Object.FindAnyObjectByType<CalibrationRoom>();
            if (room != null)
            {
                foreach (CalibrationQuestion q in room.questions)
                    lines[q.id] = q.text;

                if (room.startAutomatically) // doar camera de calibrare are mesaj de inceput si de final
                {
                    lines[CalibrationRoom.IntroKey] = CalibrationRoom.MessageSpeech(CalibrationRoom.IntroTitle, CalibrationRoom.IntroBody);
                    lines[CalibrationRoom.OutroKey] = CalibrationRoom.MessageSpeech(CalibrationRoom.OutroTitle, CalibrationRoom.OutroBody);
                }
            }

            if (Object.FindAnyObjectByType<MainMenu>() != null)
                lines[MainMenu.ChoiceKey] = MainMenu.ChoiceQuestion;

            LiftScenario lift = Object.FindAnyObjectByType<LiftScenario>();
            if (lift != null)
            {
                lines[LiftScenario.IntroKey] = CalibrationRoom.MessageSpeech(LiftScenario.IntroTitle, LiftScenario.IntroBody);
                lines[LiftScenario.DispatcherKey] = LiftScenario.DispatcherText;
                lines[LiftScenario.ChoiceKey] = LiftScenario.ChoiceQuestion;
                lines[LiftScenario.PassengerChoiceKey] = LiftScenario.PassengerChoiceQuestion;
                lines[LiftScenario.TechnicianKey] = LiftScenario.TechnicianText;
                lines[LiftScenario.PassengerFinalKey] = LiftScenario.PassengerFinalText; // usurat, deci cu vocea calma
                lines[LiftScenario.OutroKey] = CalibrationRoom.MessageSpeech(LiftScenario.OutroTitle, LiftScenario.OutroBody);

                for (int i = 0; i < LiftScenario.PassengerPanicLines.Length; i++)
                    panickedLines[LiftScenario.PassengerKeyPrefix + (i + 1)] = LiftScenario.PassengerPanicLines[i];
                for (int i = 0; i < LiftScenario.PassengerReactions.Length; i++)
                    panickedLines[LiftScenario.PassengerReactionKeyPrefix + (i + 1)] = LiftScenario.PassengerReactions[i];
            }

            OfficeScenario office = Object.FindAnyObjectByType<OfficeScenario>();
            if (office != null)
            {
                lines[OfficeScenario.IntroKey] = CalibrationRoom.MessageSpeech(OfficeScenario.IntroTitle, OfficeScenario.IntroBody);

                lines[OfficeScenario.OutroKey] = CalibrationRoom.MessageSpeech(OfficeScenario.OutroTitle, OfficeScenario.OutroBody);

                // colega: deocamdata cu vocea de barbat (calma), pana avem inregistrarile
                for (int i = 0; i < OfficeScenario.ColleagueLines.Length; i++)
                    lines[OfficeScenario.ColleagueKeyPrefix + (i + 1)] = OfficeScenario.ColleagueLines[i];

                lines[OfficeScenario.BossChoiceKey] = OfficeScenario.BossChoiceQuestion;
                for (int i = 0; i < OfficeScenario.BossLines.Length; i++)
                    angryLines[OfficeScenario.BossKeyPrefix + (i + 1)] = OfficeScenario.BossLines[i];
                for (int i = 0; i < OfficeScenario.BossReactions.Length; i++)
                    angryLines[OfficeScenario.BossReactionKeyPrefix + (i + 1)] = OfficeScenario.BossReactions[i];
            }

            if (lines.Count == 0)
            {
                EditorUtility.DisplayDialog("Nimic de citit", "Scena deschisă nu are întrebări pentru narator.", "OK");
                return;
            }

            // fisierele vechi se sterg si se fac din nou
            string folder = Path.Combine(Application.dataPath, "Resources/Narration", SceneManager.GetActiveScene().name);
            Directory.CreateDirectory(folder);
            foreach (string oldFile in Directory.GetFiles(folder, "*.wav*"))
                File.Delete(oldFile);

            // fiecare replica, cu vocea ei: calma pentru narator, agitata pentru pasager, nervoasa pentru sef
            var jobs = new List<(string key, string text, string voice)>();
            foreach (var line in lines)
                jobs.Add((line.Key, line.Value, CalmVoice));
            foreach (var line in panickedLines)
                jobs.Add((line.Key, line.Value, PanickedVoice));
            foreach (var line in angryLines)
                jobs.Add((line.Key, line.Value, AngryVoice));

            int done = 0;
            foreach (var job in jobs)
            {
                EditorUtility.DisplayProgressBar("Piper TTS", job.key, (float)done / jobs.Count);
                string text = job.text.Replace("\n", " ");
                bool ok = RunPiper(exe, model, job.voice, text, Path.Combine(folder, job.key + ".wav"));
                if (!ok) break;
                done++;
            }

            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();
            UnityEngine.Debug.Log("Vocea a fost generata: " + done + " fisiere in " + folder);
        }

        static bool RunPiper(string exe, string model, string voice, string text, string wavPath)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = exe;
            info.Arguments = "--model \"" + model + "\" --output_file \"" + wavPath + "\" " + voice;
            info.WorkingDirectory = Path.GetDirectoryName(exe);
            info.UseShellExecute = false;
            info.RedirectStandardInput = true;
            info.RedirectStandardError = true;
            info.CreateNoWindow = true;

            Process piper = Process.Start(info);

            // textul se trimite ca UTF-8, altfel se pierd diacriticele
            byte[] bytes = new UTF8Encoding(false).GetBytes(text + "\n");
            piper.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
            piper.StandardInput.Close();

            string log = piper.StandardError.ReadToEnd();
            piper.WaitForExit();

            if (piper.ExitCode != 0 || !File.Exists(wavPath))
            {
                UnityEngine.Debug.LogError("Piper nu a putut genera " + wavPath + "\n" + log);
                return false;
            }
            return true;
        }
    }
}
