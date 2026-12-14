using System.Collections;
using PsyEval.Calibration;
using PsyEval.Characters;
using PsyEval.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace PsyEval.Lift
{
    // Scenariul "Liftul blocat":
    // faza 0: hol -> cheama liftul -> intra in cabina -> liftul urca -> prima intrebare (calm)
    // faza 1: liftul se opreste brusc intre etaje -> liniste -> intrebarea despre starea de acum
    // faza 2: lumina palpaie -> pana de curent, lumina de avarie -> dispecerul la interfon -> decizie -> intrebare
    // faza 3: celalalt pasager intra in panica -> decizie (cum reactionati) -> pasagerul raspunde
    // faza 4: tehnicianul reporneste liftul -> revine curentul -> liftul ajunge la etajul 5 -> usile se deschid
    //         -> pasagerul iese -> ultimele intrebari -> rezultatele se salveaza -> mesaj de final
    //
    // In modelul elevator0.2.fbx holul si cabina sunt unul langa altul, asa ca la pornire
    // mutam piesele cabinei in spatele usii din hol.
    public class LiftScenario : MonoBehaviour
    {
        [Header("Legaturi")]
        public CalibrationRoom panel;
        public Transform elevatorModel;
        public BackgroundMusic cabinMusic;
        public Light[] buildingLights; // luminile din hol, se sting la pana de curent

        [Header("Piesele din model")]
        public string[] cabinParts =
        {
            "Cube.010", "Cube.012", "Cube.013", "Cube.014", "Cube.018", "Plane.001", "Cylinder",
            "Cylinder.002", "Cylinder.003", "Cylinder.004", "Cylinder.005", "Cylinder.006", "Cylinder.007",
            "Cylinder.008", "Cylinder.009", "Cylinder.010", "Cylinder.011", "Cylinder.012", "Cylinder.013", "Cylinder.014"
        };
        public string leftDoor = "Plane.002";
        public string rightDoor = "Plane.003";
        public string callButton = "Cylinder.001";

        [Header("Pozitii (fata de model)")]
        public Vector3 cabinOffset = new Vector3(-2.535f, -0.09f, -2.88f); // cat mutam cabina
        public Vector3 hallStandPoint = new Vector3(0f, 0.57f, -0.5f);
        public Vector3 cabinStandPoint = new Vector3(0f, 0.57f, -3.45f);
        public Vector3 cabinLightPoint = new Vector3(-0.06f, 2.45f, -3.31f);
        public Vector3 floorDisplayPoint = new Vector3(0f, 2.495f, -2.34f);
        public float eyeHeight = 1.65f; // inaltimea ochilor, in picioare

        [Header("Usi si calatorie")]
        public float doorTravel = 0.76f; // cat gliseaza fiecare usa
        public float doorSeconds = 2f;
        public float callWaitSeconds = 3f;
        public float secondsPerFloor = 3.5f;
        public string[] floorLabels = { "P", "1", "2", "3", "4" };
        public float stopDelaySeconds = 2f; // dupa etajul 4, cat mai urca pana se blocheaza
        public float silenceSeconds = 4f;   // liniste dupa oprire, inainte de intrebare

        [Header("Oprirea brusca")]
        public float joltDrop = 0.06f;    // cat cade cabina (in unitatile modelului)
        public float joltShake = 0.035f;  // cat de tare tremura la inceput
        public float joltSeconds = 0.9f;  // cat dureaza tremuratul

        [Header("Sunete (daca sunt goale, se genereaza din cod)")]
        public AudioClip chimeClip;
        public AudioClip beepClip;
        public AudioClip doorClip;
        public AudioClip humClip;
        public AudioClip stopClip;
        public AudioClip buzzClip;
        public AudioClip sparkClip;
        [Range(0f, 1f)] public float buzzVolume = 0.35f;
        [Range(0f, 1f)] public float humVolume = 0.2f;
        [Range(0f, 1f)] public float effectsVolume = 0.6f;
        [Range(0f, 1f)] public float stopVolume = 1f;

        [Header("Pasagerul (faza 3)")]
        public GameObject passengerModel; // Assets/Characters/Pasager/Pasager.fbx (animatii Legacy)
        public Vector3 passengerPoint = new Vector3(0.55f, 0.57f, -3.15f); // unde sta (podeaua cabinei), in dreapta pacientului
        [Range(0f, 1f)] public float passengerVolume = 0.9f;
        // Inregistrari cu un actor real. Daca sunt completate, au prioritate fata de vocea Piper.
        // Ordinea e aceeasi ca in PassengerPanicLines si PassengerReactions.
        public AudioClip[] passengerPanicRecordings;
        public AudioClip[] passengerReactionRecordings;
        public AudioClip passengerFinalRecording;

        // textul de la inceput (il foloseste si generatorul de voce)
        public const string IntroKey = "lift-intro";
        public const string IntroTitle = "Liftul";
        public const string IntroBody = "Vă aflați în holul unei clădiri de birouri. Urmează să urcați cu liftul până la etajul 8.";
        const string IntroHint = "Apăsați trăgaciul pentru a chema liftul   ·   B / Y = ascultați din nou";

        // faza 2: vocea dispecerului si decizia
        public const string DispatcherKey = "LIFT-DISPECER";
        public const string DispatcherText = "Aici dispeceratul. Am primit semnalul. Un tehnician ajunge în aproximativ 20 de minute.";
        public const string ChoiceKey = "LIFT-ALEGERE";
        public const string ChoiceQuestion = "Liftul s-a blocat între etaje. Ce faceți?";
        public static readonly string[] ChoiceOptions =
        {
            "Apăs butonul de alarmă",
            "Vorbesc din nou la interfon",
            "Încerc să forțez ușile",
            "Aștept calm"
        };
        const int RiskyChoice = 3; // "Încerc să forțez ușile"

        // faza 3: pasagerul in panica (voce Piper deocamdata, se inlocuieste cu un actor)
        // fisierele audio se numesc LIFT-PASAGER-1.wav, LIFT-PASAGER-2.wav ... si LIFT-PASAGER-RASPUNS-1.wav ...
        public const string PassengerKeyPrefix = "LIFT-PASAGER-";
        public const string PassengerReactionKeyPrefix = "LIFT-PASAGER-RASPUNS-";
        public static readonly string[] PassengerPanicLines =
        {
            "Douăzeci de minute?! Nu, nu, nu... nu pot sta aici douăzeci de minute!",
            "E din ce în ce mai cald. Nu mai am aer... simțiți și dumneavoastră?",
            "Trebuie să ieșim de aici. Vă rog, ajutați-mă să deschidem ușile!"
        };

        public const string PassengerChoiceKey = "LIFT-PASAGER-ALEGERE";
        public const string PassengerChoiceQuestion = "Celălalt pasager intră în panică. Ce faceți?";
        public static readonly string[] PassengerChoiceOptions =
        {
            "Îi vorbesc calm, îl liniștesc",
            "Îl ajut să forțeze ușile",
            "Îi spun să tacă",
            "Nu spun nimic, aștept"
        };
        const int PassengerRiskyChoice = 2; // "Îl ajut să forțeze ușile"

        // animatiile din Pasager.fbx, pe rand pentru fiecare replica de panica
        static readonly string[] PassengerPanicAnimations = { "HandsOnHead", "Breathless", "Pleading" };

        // ce raspunde pasagerul, pe rand pentru fiecare varianta de mai sus
        public static readonly string[] PassengerReactions =
        {
            "Bine... bine. Respir. Mulțumesc că îmi vorbiți.",
            "Nu se mișcă! Trageți mai tare! Haideți, vă rog!",
            "Ușor de zis pentru dumneavoastră! Eu nu mai pot respira aici!",
            "Nu spuneți nimic? Chiar nu vă pasă? Nu mai pot..."
        };
        static readonly string[] PassengerReactionAnimations = { "CalmingDown", "ForceDoors", "HandsOnHead", "Breathless" };

        // faza 4: finalul. Textele se potrivesc cu orice alegere din faza 3
        // (de ex. "departati-va de usi" explica de ce pasagerul care forta usile se intoarce la locul lui).
        public const string TechnicianKey = "LIFT-TEHNICIAN";
        public const string TechnicianText = "Aici tehnicianul de serviciu. Am găsit problema și repornim liftul. " +
                                             "Vă rog să vă depărtați de uși și să rămâneți pe loc. Vă ducem la etajul cinci.";
        public const string PassengerFinalKey = "LIFT-PASAGER-FINAL";
        public const string PassengerFinalText = "Slavă Domnului... Îmi pare rău că m-am speriat așa.";
        const string ArrivalFloor = "5";
        public const string OutroKey = "lift-final";
        public const string OutroTitle = "Vă mulțumim!";
        public const string OutroBody = "Liftul a ajuns la etajul cinci, iar partea aceasta s-a încheiat.\nPuteți rămâne liniștit, ați terminat.";
        const string OutroHint = "Apăsați trăgaciul pentru a încheia";

        // in Unity modelul pasagerului priveste spre -Z, asa ca il intoarcem cu 180 de grade fata de directia dorita
        static readonly Quaternion PassengerFacingFix = Quaternion.Euler(0f, 180f, 0f);
        const float PassengerWalkSpeed = 1.1f;      // m/s
        const float PassengerWalkClipSpeed = 1.71f; // cu cat avanseaza animatia "Walk" pe secunda, la viteza normala
        const float PassengerDoorDistance = 0.58f; // cat de departe de usi sta cand incearca sa le deschida

        OVRCameraRig rig;
        ScreenFader fader;
        Transform cabin;
        Transform doorLeft, doorRight, button;
        Vector3 doorLeftClosed, doorRightClosed;
        Color buttonColor;
        AudioSource hum;
        Text floorText;
        bool passedLastFloor;
        Light cabinLight;
        AudioSource intercom;
        AudioSource buzz;
        AudioSource passengerVoice;
        Transform passenger;
        Animation passengerAnimation;
        string passengerClip;          // animatia pe care o face acum pasagerul
        Vector3 passengerHome;         // locul lui din cabina
        Color cabinLightColor;         // ca sa refacem lumina dupa pana de curent
        float cabinLightIntensity;
        Color ambientBeforeOutage;

        IEnumerator Start()
        {
            rig = FindAnyObjectByType<OVRCameraRig>();
            fader = ScreenFader.Create(rig.centerEyeAnchor);
            fader.Set(1f); // incepem cu ecranul negru

            SetupModel();
            CreateFloorDisplay();
            SetupSounds();

            while (!panel.IsReady()) yield return null;
            yield return new WaitForSeconds(0.6f);

            PlaceRig(hallStandPoint, Vector3.back); // in hol, cu fata spre usa liftului
            yield return fader.FadeTo(0f, 1.5f);

            yield return Phase0();
            yield return Phase1();
            yield return Phase2();
            yield return Phase3();
            yield return Phase4();
        }

        // ---------- faza 0: intrarea in lift ----------

        IEnumerator Phase0()
        {
            panel.BeginExternalSession();
            panel.PlacePanel(-elevatorModel.forward); // in hol: spre usa liftului
            yield return panel.ShowNotice(IntroKey, IntroTitle, IntroBody, IntroHint);

            // pacientul cheama liftul
            PlaySound(beepClip, button.position);
            SetButtonLight(true);
            yield return new WaitForSeconds(callWaitSeconds);

            // liftul a sosit
            PlaySound(chimeClip, DoorCenter());
            yield return new WaitForSeconds(0.6f);
            yield return MoveDoors(true);
            yield return new WaitForSeconds(1.2f);

            // intra in cabina: ecranul se intuneca, il mutam, apoi se lumineaza (fara rau de miscare)
            yield return fader.FadeTo(1f, 0.8f);
            PlaceRig(cabinStandPoint, Vector3.forward); // cu fata spre usi
            SetButtonLight(false);
            yield return new WaitForSeconds(0.4f);
            yield return fader.FadeTo(0f, 0.8f);

            yield return new WaitForSeconds(1.5f);
            yield return MoveDoors(false);

            // liftul porneste
            yield return new WaitForSeconds(0.8f);
            StartCoroutine(Ride());
            yield return new WaitForSeconds(3f);

            panel.PlacePanel(elevatorModel.forward); // in cabina: spre usi
            yield return panel.AskQuestionById("LIFT-SPATIU");

            Debug.Log("Liftul: faza 0 s-a terminat.");
        }

        // liftul urca: muzica, zumzet si afisajul numara etajele
        IEnumerator Ride()
        {
            if (cabinMusic != null) cabinMusic.Play();
            hum.volume = humVolume;
            hum.Play();

            for (int i = 0; i < floorLabels.Length; i++)
            {
                floorText.text = "▲ " + floorLabels[i];
                yield return new WaitForSeconds(secondsPerFloor);
            }
            passedLastFloor = true; // a trecut de etajul 4, faza 1 il poate opri
        }

        // ---------- faza 1: liftul se blocheaza intre etaje ----------

        IEnumerator Phase1()
        {
            // asteptam ca liftul sa treaca de ultimul etaj afisat (daca pacientul a raspuns repede)
            while (!passedLastFloor) yield return null;
            yield return new WaitForSeconds(stopDelaySeconds);

            // oprirea brusca: zgomot, vibratie, smucitura
            AudioSource.PlayClipAtPoint(stopClip, rig.centerEyeAnchor.position, stopVolume);
            if (cabinMusic != null) cabinMusic.StopNow();
            hum.Stop();
            floorText.text = "– –";
            StartCoroutine(VibrateControllers(0.6f));
            StartCoroutine(LightDip());
            PassengerAnimate("Nervous"); // pasagerul se sperie si incepe sa se agite
            yield return JoltCabin();

            // cateva secunde de liniste, apoi intrebarea
            yield return new WaitForSeconds(silenceSeconds);
            panel.PlacePanel(elevatorModel.forward);
            yield return panel.AskQuestionById("LIFT-STARE");

            Debug.Log("Liftul: faza 1 s-a terminat.");
        }

        // ---------- faza 2: asteptarea (lumina de avarie, interfonul, decizia) ----------

        IEnumerator Phase2()
        {
            yield return new WaitForSeconds(2f);
            yield return EmergencyLights();
            yield return new WaitForSeconds(2f);

            // dispecerul vorbeste prin interfon (doua bipuri, apoi vocea)
            PlaySound(beepClip, intercom.transform.position);
            yield return new WaitForSeconds(0.3f);
            PlaySound(beepClip, intercom.transform.position);
            yield return new WaitForSeconds(0.8f);
            intercom.Play();
            while (intercom.isPlaying) yield return null;
            yield return new WaitForSeconds(1.5f);

            // decizia sub presiune, apoi cum o evalueaza singur
            panel.PlacePanel(elevatorModel.forward);
            yield return panel.AskChoice(ChoiceKey, ChoiceQuestion, ChoiceOptions, RiskyChoice);
            yield return panel.AskQuestionById("LIFT-DECIZIE");

            Debug.Log("Liftul: faza 2 s-a terminat.");
        }

        // ---------- faza 3: celalalt pasager intra in panica ----------

        IEnumerator Phase3()
        {
            yield return new WaitForSeconds(2f);

            // pasagerul vorbeste, cu pauze scurte intre replici (din ce in ce mai agitat)
            for (int i = 0; i < PassengerPanicLines.Length; i++)
            {
                PassengerAnimate(PassengerPanicAnimations[i]);
                yield return PassengerSays(passengerPanicRecordings, i, PassengerKeyPrefix + (i + 1));
                yield return new WaitForSeconds(1.2f);
            }

            // cum reactioneaza pacientul la panica celuilalt
            panel.PlacePanel(elevatorModel.forward);
            yield return panel.AskChoice(PassengerChoiceKey, PassengerChoiceQuestion, PassengerChoiceOptions, PassengerRiskyChoice);

            // pasagerul raspunde in functie de alegere
            int choice = panel.Result.choices[panel.Result.choices.Count - 1].choice;
            yield return new WaitForSeconds(0.5f);
            if (choice == PassengerRiskyChoice)
                yield return WalkPassengerToDoors(); // merge pana la usi, abia apoi incearca sa le deschida
            PassengerAnimate(PassengerReactionAnimations[choice - 1]);
            yield return PassengerSays(passengerReactionRecordings, choice - 1, PassengerReactionKeyPrefix + choice);
            yield return new WaitForSeconds(1.5f);

            Debug.Log("Liftul: faza 3 s-a terminat.");
        }

        // ---------- faza 4: liftul porneste din nou si scenariul se incheie ----------

        IEnumerator Phase4()
        {
            yield return new WaitForSeconds(2f);

            // tehnicianul vorbeste la interfon; pasagerul se opreste si asculta
            PlaySound(beepClip, intercom.transform.position);
            yield return new WaitForSeconds(0.3f);
            PlaySound(beepClip, intercom.transform.position);
            if (passengerClip != "CalmingDown")
                PassengerAnimate("Nervous");
            yield return new WaitForSeconds(0.8f);

            intercom.clip = Resources.Load<AudioClip>("Narration/Lift/" + TechnicianKey);
            intercom.pitch = 0.94f; // alta persoana decat dispecerul, vocea e putin mai grava
            if (intercom.clip != null)
            {
                intercom.Play();
                while (intercom.isPlaying) yield return null;
            }
            else
            {
                Debug.LogWarning("Lipseste vocea tehnicianului. Rulati PsyEval > Genereaza vocea.");
                yield return new WaitForSeconds(3f);
            }

            // daca pasagerul era la usi, asculta si se intoarce la locul lui
            // (comparam doar pe orizontala: la oprire cabina, si pasagerul odata cu ea, a coborat putin)
            Vector3 awayFromHome = passenger != null ? passenger.position - passengerHome : Vector3.zero;
            awayFromHome.y = 0f;
            if (awayFromHome.magnitude > 0.05f)
            {
                yield return WalkPassenger(passengerHome);
                yield return TurnPassenger(PatientPosition() - passenger.position, 0.5f);
                PassengerAnimate("Nervous");
            }
            yield return new WaitForSeconds(1.5f);

            // revine curentul, apoi liftul porneste spre etajul 5
            yield return RestoreLights();
            yield return new WaitForSeconds(1f);

            hum.volume = humVolume;
            hum.Play();
            floorText.text = "▲ " + floorLabels[floorLabels.Length - 1];
            StartCoroutine(LevelCabin(1.5f)); // cabina revine la nivel dupa ce cazuse putin la oprire
            PassengerAnimate("CalmingDown");
            yield return new WaitForSeconds(1.5f);
            yield return PassengerSays(new[] { passengerFinalRecording }, 0, PassengerFinalKey);
            yield return new WaitForSeconds(1.5f);
            floorText.text = ArrivalFloor;
            hum.Stop();

            // a ajuns: clopotel, usile se deschid spre hol
            yield return new WaitForSeconds(0.6f);
            PlaySound(chimeClip, DoorCenter());
            yield return new WaitForSeconds(0.6f);
            yield return MoveDoors(true);

            // pasagerul iese primul si se da la o parte, in hol
            if (passenger != null)
            {
                yield return new WaitForSeconds(0.5f);
                yield return WalkPassenger(DoorCenter() + elevatorModel.forward * 0.35f);
                yield return WalkPassenger(DoorCenter() + elevatorModel.forward * 1.1f - elevatorModel.right * 0.5f);
                yield return TurnPassenger(PatientPosition() - passenger.position, 0.5f);
                PassengerAnimate("Idle");
            }
            yield return new WaitForSeconds(1f);

            // ultimele intrebari, acum ca s-a terminat
            panel.PlacePanel(elevatorModel.forward);
            yield return panel.AskQuestionById("LIFT-STARE-2");
            yield return panel.AskQuestionById("LIFT-SPATIU-2");

            panel.FinishExternalSession(); // salveaza rezultatele (JSON)
            yield return panel.ShowNotice(OutroKey, OutroTitle, OutroBody, OutroHint);
            yield return fader.FadeTo(1f, 2f);

            Debug.Log("Liftul: scenariul s-a incheiat.");
            ReturnToMenu.Load();
        }

        // revine curentul: lumina clipeste de doua ori (rar), apoi totul se aprinde normal
        IEnumerator RestoreLights()
        {
            cabinLight.color = cabinLightColor;
            for (int i = 0; i < 2; i++)
            {
                cabinLight.intensity = cabinLightIntensity * 0.5f;
                yield return new WaitForSeconds(0.25f);
                cabinLight.intensity = 0f;
                yield return new WaitForSeconds(0.35f);
            }
            cabinLight.intensity = cabinLightIntensity;
            foreach (Light l in buildingLights)
                l.enabled = true;
            RenderSettings.ambientLight = ambientBeforeOutage;
        }

        // cabina urca lin inapoi la nivelul normal (dupa ce a cazut cativa centimetri la oprire)
        IEnumerator LevelCabin(float seconds)
        {
            Vector3 start = cabin.localPosition;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                cabin.localPosition = Vector3.Lerp(start, cabinOffset, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            cabin.localPosition = cabinOffset;
        }

        Vector3 PatientPosition()
        {
            return elevatorModel.TransformPoint(cabinStandPoint);
        }

        // reda o replica a pasagerului si asteapta sa se termine.
        // Foloseste inregistrarea actorului daca exista, altfel vocea generata cu Piper.
        IEnumerator PassengerSays(AudioClip[] recordings, int index, string key)
        {
            AudioClip clip;
            bool isRecording = recordings != null && index < recordings.Length && recordings[index] != null;
            if (isRecording)
                clip = recordings[index];
            else
                clip = Resources.Load<AudioClip>("Narration/Lift/" + key);

            if (clip == null)
            {
                Debug.LogWarning("Lipseste vocea pasagerului pentru " + key + ". Rulati PsyEval > Genereaza vocea.");
                yield return new WaitForSeconds(2f); // fara voce, doar o pauza, ca scenariul sa mearga mai departe
                yield break;
            }

            // vocea Piper e aceeasi ca a naratorului, asa ca o facem putin mai inalta; actorul ramane neschimbat
            passengerVoice.pitch = isRecording ? 1f : 1.06f;
            passengerVoice.clip = clip;
            passengerVoice.Play();
            while (passengerVoice.isPlaying) yield return null;
        }

        // trece lin la o alta animatie a pasagerului (toate animatiile sunt in bucla)
        void PassengerAnimate(string clipName)
        {
            if (passengerAnimation == null) return;
            if (passengerAnimation[clipName] == null)
            {
                Debug.LogWarning("Pasagerul nu are animatia " + clipName);
                return;
            }
            passengerAnimation.CrossFade(clipName, 0.5f);
            passengerClip = clipName;
        }

        // pasagerul se intoarce si merge pana in fata usilor (putin spre partea lui), apoi se opreste cu fata la usi
        IEnumerator WalkPassengerToDoors()
        {
            if (passenger == null) yield break;
            yield return WalkPassenger(DoorCenter() - elevatorModel.forward * PassengerDoorDistance + elevatorModel.right * 0.2f);
            yield return TurnPassenger(elevatorModel.forward, 0.4f);
        }

        // pasagerul se intoarce spre un punct si merge pana acolo (ramane la aceeasi inaltime)
        IEnumerator WalkPassenger(Vector3 target)
        {
            if (passenger == null) yield break;
            target.y = passenger.position.y;

            PassengerAnimate("Walk");
            yield return TurnPassenger(target - passenger.position, 0.4f);

            while (Vector3.Distance(passenger.position, target) > 0.02f)
            {
                passenger.position = Vector3.MoveTowards(passenger.position, target, PassengerWalkSpeed * Time.deltaTime);
                yield return null;
            }
        }

        // roteste pasagerul pe loc, lin, ca sa priveasca intr-o directie
        IEnumerator TurnPassenger(Vector3 direction, float seconds)
        {
            if (passenger == null) yield break;
            direction.y = 0f;
            Quaternion start = passenger.rotation;
            Quaternion end = Quaternion.LookRotation(direction) * PassengerFacingFix;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                passenger.rotation = Quaternion.Slerp(start, end, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            passenger.rotation = end;
        }

        // cauta un os dupa nume in ierarhia modelului (de ex. "Head")
        static Transform FindChild(Transform root, string childName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                if (t.name == childName) return t;
            return null;
        }

        // lumina palpaie, se ia curentul, apoi porneste lumina rosie de avarie
        // palpaitul e lent (sub 3 ori pe secunda), ca sa fie sigur pentru persoanele fotosensibile
        IEnumerator EmergencyLights()
        {
            Vector3 lamp = cabinLight.transform.position;
            buzz.volume = buzzVolume;
            buzz.Play(); // bazaitul electric tine cat palpaie lumina

            float normal = cabinLight.intensity;
            for (int i = 0; i < 4; i++)
            {
                cabinLight.intensity = 0.2f;
                PlaySound(sparkClip, lamp); // pocnitura la fiecare clipire
                yield return new WaitForSeconds(0.2f);
                cabinLight.intensity = normal;
                yield return new WaitForSeconds(Random.Range(0.4f, 0.9f));
            }

            // pana de curent: o scanteie mai mare, apoi se sting toate luminile, inclusiv cele din cladire
            AudioSource.PlayClipAtPoint(sparkClip, lamp, 1f);
            buzz.Stop();
            ambientBeforeOutage = RenderSettings.ambientLight;
            cabinLight.intensity = 0f;
            foreach (Light l in buildingLights)
                l.enabled = false;
            RenderSettings.ambientLight = new Color(0.08f, 0.08f, 0.08f);
            yield return new WaitForSeconds(1f);

            // lumina de avarie
            cabinLight.color = new Color(1f, 0.12f, 0.08f);
            cabinLight.intensity = 1f;
        }

        // cabina cade brusc cativa centimetri si tremura, iar tremuratul scade treptat
        IEnumerator JoltCabin()
        {
            Vector3 start = cabin.localPosition;
            Vector3 end = start + Vector3.down * joltDrop; // ramane putin mai jos

            for (float t = 0f; t < joltSeconds; t += Time.deltaTime)
            {
                float fall = Mathf.Min(1f, t / 0.08f);    // caderea are loc in primele 0.08 s
                float strength = 1f - t / joltSeconds;    // tremuratul se stinge
                Vector3 shake = Random.insideUnitSphere * joltShake * strength;
                cabin.localPosition = Vector3.Lerp(start, end, fall) + shake;
                yield return null;
            }
            cabin.localPosition = end;
        }

        // lumina se stinge o clipa la impact (un singur clipit)
        IEnumerator LightDip()
        {
            float normal = cabinLight.intensity;
            cabinLight.intensity = 0.15f;
            yield return new WaitForSeconds(0.15f);
            cabinLight.intensity = normal;
        }

        IEnumerator VibrateControllers(float seconds)
        {
            OVRInput.SetControllerVibration(1f, 0.8f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(1f, 0.8f, OVRInput.Controller.RTouch);
            yield return new WaitForSeconds(seconds);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        }

        // ---------- usi si buton ----------

        Vector3 DoorCenter()
        {
            return (doorLeft.position + doorRight.position) / 2f;
        }

        IEnumerator MoveDoors(bool open)
        {
            PlaySound(doorClip, DoorCenter());

            // distanta e in unitatile modelului, ca sa mearga si daca modelul e scalat
            Vector3 side = elevatorModel.TransformVector(Vector3.right * doorTravel);
            Vector3 leftStart = doorLeft.position;
            Vector3 rightStart = doorRight.position;
            Vector3 leftEnd = open ? doorLeftClosed - side : doorLeftClosed;
            Vector3 rightEnd = open ? doorRightClosed + side : doorRightClosed;

            for (float t = 0f; t < doorSeconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / doorSeconds); // porneste si se opreste lin
                doorLeft.position = Vector3.Lerp(leftStart, leftEnd, k);
                doorRight.position = Vector3.Lerp(rightStart, rightEnd, k);
                yield return null;
            }
            doorLeft.position = leftEnd;
            doorRight.position = rightEnd;
        }

        void SetButtonLight(bool on)
        {
            Renderer r = button.GetComponent<Renderer>();
            if (on)
                r.material.color = new Color(1f, 0.72f, 0.2f); // portocaliu
            else
                r.material.color = buttonColor;
        }

        // muta pacientul: ochii deasupra punctului dat, privind in directia data
        void PlaceRig(Vector3 point, Vector3 direction)
        {
            Transform head = rig.centerEyeAnchor;

            // capul poate fi deja intors fata de rig, asa ca rotim rig-ul cu diferenta
            float headTurn = head.localEulerAngles.y;
            rig.transform.rotation = Quaternion.LookRotation(elevatorModel.TransformDirection(direction)) * Quaternion.Euler(0f, -headTurn, 0f);

            // la fel si cu pozitia: scadem unde e capul fata de rig, ca ochii sa ajunga exact la eyeHeight
            Vector3 headOffset = head.position - rig.transform.position;
            Vector3 target = elevatorModel.TransformPoint(point) + Vector3.up * eyeHeight;
            rig.transform.position = target - headOffset;
        }

        void PlaySound(AudioClip clip, Vector3 position)
        {
            AudioSource.PlayClipAtPoint(clip, position, effectsVolume);
        }

        // ---------- pregatirea scenei ----------

        void SetupModel()
        {
            // fisierul FBX vine cu o camera si o lumina, care ar incurca scena VR
            foreach (Camera c in elevatorModel.GetComponentsInChildren<Camera>(true))
                c.gameObject.SetActive(false);
            foreach (Light l in elevatorModel.GetComponentsInChildren<Light>(true))
                l.gameObject.SetActive(false);

            // grupam piesele cabinei si le mutam in spatele usii
            cabin = new GameObject("Cabina").transform;
            cabin.SetParent(elevatorModel, false);
            foreach (string part in cabinParts)
            {
                Transform t = elevatorModel.Find(part);
                if (t != null) t.SetParent(cabin, true);
                else Debug.LogWarning("Nu gasesc piesa " + part + " in modelul liftului.");
            }
            cabin.localPosition = cabinOffset;

            // lumina din tavanul cabinei
            GameObject lightObject = new GameObject("Lumina cabina");
            lightObject.transform.position = elevatorModel.TransformPoint(cabinLightPoint);
            lightObject.transform.SetParent(cabin, true);
            cabinLight = lightObject.AddComponent<Light>();
            cabinLight.type = LightType.Point;
            cabinLight.range = 4f;
            cabinLight.intensity = 1.2f;
            cabinLight.color = new Color(1f, 0.96f, 0.88f);
            cabinLightColor = cabinLight.color;
            cabinLightIntensity = cabinLight.intensity;

            doorLeft = elevatorModel.Find(leftDoor);
            doorRight = elevatorModel.Find(rightDoor);
            button = elevatorModel.Find(callButton);
            doorLeftClosed = doorLeft.position;
            doorRightClosed = doorRight.position;
            buttonColor = button.GetComponent<Renderer>().material.color;
        }

        // afisajul cu etajul de deasupra usii (un panou mic cu text portocaliu)
        void CreateFloorDisplay()
        {
            GameObject display = new GameObject("Afisaj etaj");
            display.transform.position = elevatorModel.TransformPoint(floorDisplayPoint);
            display.transform.rotation = elevatorModel.rotation;
            display.transform.SetParent(cabin, true);

            Canvas canvas = display.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            display.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            RectTransform rect = display.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(260f, 110f);
            rect.localScale = Vector3.one * 0.001f; // 260 x 110 mm

            Image background = new GameObject("Fundal").AddComponent<Image>();
            background.transform.SetParent(display.transform, false);
            background.rectTransform.sizeDelta = rect.sizeDelta;
            background.color = new Color(0.06f, 0.06f, 0.07f);

            floorText = new GameObject("Etaj").AddComponent<Text>();
            floorText.transform.SetParent(display.transform, false);
            floorText.rectTransform.sizeDelta = rect.sizeDelta;
            floorText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            floorText.fontSize = 72;
            floorText.fontStyle = FontStyle.Bold;
            floorText.alignment = TextAnchor.MiddleCenter;
            floorText.color = new Color(1f, 0.62f, 0.1f);
            floorText.text = floorLabels[0];
        }

        void SetupSounds()
        {
            if (chimeClip == null) chimeClip = LiftSounds.Chime();
            if (beepClip == null) beepClip = LiftSounds.Beep();
            if (doorClip == null) doorClip = LiftSounds.DoorMotor(doorSeconds);
            if (humClip == null) humClip = LiftSounds.Hum();
            if (stopClip == null) stopClip = LiftSounds.Clunk();
            if (buzzClip == null) buzzClip = LiftSounds.Buzz();
            if (sparkClip == null) sparkClip = LiftSounds.Spark();

            // bazaitul vine din lampa cabinei
            buzz = cabinLight.gameObject.AddComponent<AudioSource>();
            buzz.clip = buzzClip;
            buzz.loop = true;
            buzz.playOnAwake = false;
            buzz.spatialBlend = 1f;

            hum = cabin.gameObject.AddComponent<AudioSource>();
            hum.clip = humClip;
            hum.loop = true;

            // difuzorul interfonului, pe panoul cu butoane din cabina
            GameObject speaker = new GameObject("Interfon");
            speaker.transform.position = cabin.Find("Cube.018").position;
            speaker.transform.SetParent(cabin, true);
            intercom = speaker.AddComponent<AudioSource>();
            intercom.playOnAwake = false;
            intercom.spatialBlend = 0.7f; // se aude dinspre panou, dar destul de tare
            intercom.clip = Resources.Load<AudioClip>("Narration/Lift/" + DispatcherKey);
            if (intercom.clip == null)
                Debug.LogWarning("Lipseste vocea dispecerului. Rulati PsyEval > Genereaza vocea.");

            // filtre ca vocea sa sune ca printr-un difuzor mic de interfon
            speaker.AddComponent<AudioHighPassFilter>().cutoffFrequency = 500f;
            speaker.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3000f;
            speaker.AddComponent<AudioDistortionFilter>().distortionLevel = 0.35f;

            // pasagerul: sta in cabina, in dreapta pacientului, cu fata spre el
            Vector3 floorPoint = elevatorModel.TransformPoint(passengerPoint);
            Vector3 towardPatient = elevatorModel.TransformPoint(cabinStandPoint) - floorPoint;
            towardPatient.y = 0f;
            Transform voicePoint;
            if (passengerModel != null)
            {
                Quaternion facePatient = Quaternion.LookRotation(towardPatient) * PassengerFacingFix;
                passenger = Instantiate(passengerModel, floorPoint, facePatient).transform;
                passenger.name = "Pasager";
                passenger.SetParent(cabin, true); // tremura impreuna cu cabina la oprire
                passengerHome = passenger.position;
                passengerAnimation = passenger.GetComponentInChildren<Animation>();
                if (passengerAnimation != null)
                {
                    foreach (AnimationState state in passengerAnimation)
                        state.wrapMode = WrapMode.Loop;
                    passengerAnimation["Walk"].speed = PassengerWalkSpeed / PassengerWalkClipSpeed; // talpile sa nu alunece
                    passengerAnimation.Play("Idle");
                    passengerClip = "Idle";
                }
                voicePoint = FindChild(passenger, "Head");
                if (voicePoint == null) voicePoint = passenger;
            }
            else
            {
                // fara model: doar vocea, la inaltimea capului
                voicePoint = new GameObject("Pasager (voce)").transform;
                voicePoint.position = floorPoint + Vector3.up * 1.6f;
                voicePoint.SetParent(cabin, true);
            }

            // vocea pasagerului: sunet 3D, vine din capul lui
            passengerVoice = voicePoint.gameObject.AddComponent<AudioSource>();
            passengerVoice.playOnAwake = false;
            passengerVoice.spatialBlend = 1f;
            passengerVoice.minDistance = 1f;
            passengerVoice.volume = passengerVolume;
            if (passenger != null) TalkingMouth.Add(passenger, passengerVoice);
        }
    }
}
