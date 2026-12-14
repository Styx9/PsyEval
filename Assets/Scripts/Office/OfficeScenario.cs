using System.Collections;
using PsyEval.Calibration;
using PsyEval.Characters;
using PsyEval.Lift;
using PsyEval.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace PsyEval.Office
{
    // Scenariul "Biroul" (seful care tipa). Deocamdata sunt facute fazele 0, 1 si 2:
    // faza 0: o zi normala la birou -> pacientul trimite raportul lunar -> colega (Ioana) ii spune ca cifrele
    //         din raport sunt de la ea -> liniste, telefoane in departare -> prima intrebare (calm)
    // faza 1: seful (care citea raportul la biroul lui) loveste biroul si se ridica -> Ioana ii sopteste pacientului
    //         -> seful vine furios pana in fata biroului pacientului -> intrebarea despre starea de acum
    // faza 2: seful tipa (ii arata dosarul, il tranteste pe birou, gesticuleaza) -> pacientul alege cum reactioneaza
    //         -> seful raspunde dupa alegere si se intoarce la biroul lui -> intrebarile despre furie si decizie
    //
    // Pacientul sta pe scaun la biroul lui (Desk_39 din OfficeBuilding.fbx), colega la biroul de alaturi.
    // Biroul sefului e in capatul open space-ului, chiar in fata pacientului (la ~9 m).
    public class OfficeScenario : MonoBehaviour
    {
        [Header("Legaturi")]
        public CalibrationRoom panel;
        public Transform officeModel;
        public ControllerVisibility controllers;

        [Header("Locurile (nume de obiecte din OfficeBuilding.fbx)")]
        public string patientChair = "Chair_39";
        public string patientDesk = "Desk_39";
        public string patientComputer = "Computer_39";
        public string colleagueChair = "Chair_40";
        public string colleagueDesk = "Desk_40";
        public string colleagueComputer = "Computer_40";

        [Header("Pozitii")]
        public float patientChairPull = 0.2f;    // cat tragem scaunul pacientului spre birou
        public float seatedEyeHeight = 1.2f;     // inaltimea ochilor, pe scaun
        public int ceilingLights = 4;            // cate lampi din tavan aprindem in jurul pacientului

        [Header("Colega (Ioana)")]
        public GameObject colleagueModel; // Assets/Characters/Colega/Colega.fbx (animatii Legacy)
        public float colleagueSeatOffset = 0f; // daca pare ca pluteste deasupra scaunului sau intra in el
        [Range(0f, 1f)] public float colleagueVolume = 0.9f;
        // Inregistrari reale. Daca sunt completate, au prioritate fata de vocea Piper (care e de barbat).
        public AudioClip[] colleagueRecordings;

        [Header("Seful")]
        public GameObject bossModel; // Assets/Characters/Sef/Sef.fbx (animatii Legacy)
        public string bossChair = "Chair_Boss";
        public string bossDesk = "Desk_Boss";
        public string bossComputer = "Computer_Boss";
        public string[] bossOfficeParts = { "Desk_Boss", "Chair_Boss", "Computer_Boss", "Lamp_Boss", "Chair_Visitor" };
        public float bossDeskDistance = 4.5f;    // la cat de departe de pacient mutam biroul sefului (in model e la ~8.5 m)
        public float bossDeskSideOffset = 3.5f;  // si intr-o parte: monitorul pacientului acopera ~20 de grade in stanga si dreapta, seful trebuie sa fie mai departe de atat
        public float bossStandDistance = 1.25f;   // cat de aproape vine seful (lipit de marginea biroului pacientului, ca sa poata tranti dosarul pe el)
        public float bossSideOffset = 0.85f;     // intr-o parte, ca monitorul pacientului sa nu ascunda nici seful, nici dosarul trantit
        public float bossWalkSpeed = 1.15f;      // m/s, mers apasat
        [Range(0f, 1f)] public float bossVolume = 1f;
        // Inregistrari reale (tipetele cu vocea Piper suna fals, aici o inregistrare conteaza cel mai mult).
        // bossLineRecordings = cele 3 replici de la inceput, bossReactionRecordings = raspunsul la fiecare alegere
        public AudioClip[] bossLineRecordings;
        public AudioClip[] bossReactionRecordings;

        [Header("Sunete (daca sunt goale, se genereaza din cod)")]
        public AudioClip typingClip;
        public AudioClip phoneClip;
        public AudioClip mailSentClip;
        public AudioClip footstepClip;
        public AudioClip deskBangClip;
        public AudioClip folderSlamClip;
        [Range(0f, 1f)] public float typingVolume = 0.3f;
        [Range(0f, 1f)] public float effectsVolume = 0.5f;

        // textul de la inceput (il foloseste si generatorul de voce)
        public const string IntroKey = "birou-intro";
        public const string IntroTitle = "Biroul";
        public const string IntroBody = "Sunteți la birou, într-o zi obișnuită de lucru. Lângă dumneavoastră lucrează colega dumneavoastră, Ioana.\n" +
                                        "Tocmai ați terminat raportul lunar pentru director.";
        const string IntroHint = "Apăsați trăgaciul pentru a începe   ·   B / Y = ascultați din nou";

        // textul de la final
        public const string OutroKey = "birou-final";
        public const string OutroTitle = "Vă mulțumim!";
        public const string OutroBody = "Partea aceasta s-a încheiat.\nPuteți rămâne liniștit, ați terminat.";
        const string OutroHint = "Apăsați trăgaciul pentru a încheia";

        // replicile colegei (voce Piper deocamdata, se inlocuiesc cu inregistrari)
        // fisierele audio se numesc BIROU-COLEGA-1.wav, BIROU-COLEGA-2.wav ...
        public const string ColleagueKeyPrefix = "BIROU-COLEGA-";
        public static readonly string[] ColleagueLines =
        {
            // faza 0: pregateste faza 3 (greseala din raport e de fapt a ei)
            "Ai trimis raportul? Super! Cifrele de vânzări le-am terminat aseară, destul de târziu... sper că sunt bune. " +
            "Hai că mă întorc la mailuri.",
            // faza 1: in soapta, cand seful se ridica furios
            "Ai văzut? A citit raportul... Nu l-am văzut niciodată așa de nervos."
        };

        // faza 2: seful tipa (voce Piper deocamdata, se inlocuieste cu inregistrari)
        // fisierele audio se numesc BIROU-SEF-1.wav ... si BIROU-SEF-RASPUNS-1.wav ...
        public const string BossKeyPrefix = "BIROU-SEF-";
        public const string BossReactionKeyPrefix = "BIROU-SEF-RASPUNS-";
        public static readonly string[] BossLines =
        {
            "Ce e asta?! Ați citit măcar ce mi-ați trimis? Cifrele de vânzări sunt greșite pe tot trimestrul!",
            // aici tranteste dosarul pe birou
            "Raportul a plecat deja la director, cu semnătura mea pe el! Știți în ce situație m-ați pus?",
            "Asta înseamnă pentru dumneavoastră o muncă bine făcută? Ce aveți de spus?"
        };
        // animatiile din Sef.fbx, pe rand pentru fiecare replica de mai sus
        static readonly string[] BossLineAnimations = { "ShowFolder", "Yell1", "Yell2" };

        public const string BossChoiceKey = "BIROU-ALEGERE";
        public const string BossChoiceQuestion = "Șeful vă acuză de greșelile din raport. Ce faceți?";
        public static readonly string[] BossChoiceOptions =
        {
            "Îmi cer scuze și repar raportul",
            "Îi explic calm că verific cifrele",
            "Îi răspund la fel de tăios",
            "Spun că cifrele sunt ale Ioanei"
        };
        const int BossRiskyChoice = 3;   // "Îi răspund la fel de tăios"
        const int BlameColleagueChoice = 4;

        // ce raspunde seful, pe rand pentru fiecare varianta de mai sus
        public static readonly string[] BossReactions =
        {
            "Scuzele nu rezolvă nimic. Vreau raportul corectat pe biroul meu până la ora trei. Și verificați fiecare cifră!",
            "Trebuia verificat înainte să-l trimiteți, nu după! Până la ora trei vreau să-l văd corectat.",
            "Poftim?! Așa vorbiți cu mine? Vă controlați tonul! Discutăm despre asta mai târziu, în biroul meu.",
            "Nu mă interesează cine a scris cifrele! Raportul a plecat cu numele dumneavoastră pe el. Rezolvați!"
        };
        static readonly string[] BossReactionAnimations = { "Yell3", "Yell4", "Yell5", "Yell6" };

        // gesturile care se fac o singura data (celelalte animatii sunt in bucla)
        static readonly string[] BossOneShotAnimations =
        {
            "StandUp", "SitDown", "ShowFolder", "SlamFolder", "Yell1", "Yell2", "Yell3", "Yell4", "Yell5", "Yell6"
        };

        // in Unity modelele din Blender privesc spre -Z, asa ca le intoarcem cu 180 de grade
        static readonly Quaternion FacingFix = Quaternion.Euler(0f, 180f, 0f);
        const float ColleagueMaxTurn = 85f; // cat se poate roti colega pe scaun spre pacient
        const float ColleagueRollBack = 0.18f; // cat se trage cu scaunul in spate cand se roteste, sa nu atinga biroul cu cotul
        const float KeyboardFromScreen = 0.385f; // in modelul calculatorului, tastatura e centrata sub ecran, cu 38.5 cm mai in fata
        const float HandReach = 0.42f;           // in animatia "SitTyping" mainile sunt la 42 cm in fata scaunului
        const float ScreenGap = 0.015f;          // cat de departe de ecran punem textul (sa nu intre in monitor)
        const float BossSeatPull = 0.15f;        // cat tragem scaunul sefului spre biroul lui
        const float WalkClipSpeed = 1.73f;       // cu cat avanseaza animatia "Walk" pe secunda, la viteza normala
        const float WalkStepSeconds = 0.52f;     // cat dureaza un pas in "Walk", la viteza normala
        const float BossClearance = 0.45f;       // cat loc lasa seful intre mijlocul lui si marginea biroului cand il ocoleste
        const float BossTurnSpeed = 240f;        // grade pe secunda, cand ia colturile din mers
        const float BossChairRoll = 0.75f;       // cat aluneca scaunul lui in spate cand se ridica
        const float SlamHitSeconds = 0.57f;      // in "SlamFolder" dosarul e lipit de birou dupa 17 cadre (la 30 pe secunda)
        const float GestureFade = 0.5f;          // cat dureaza trecerea de la un gest inapoi la pozitia de asteptare

        OVRCameraRig rig;
        ScreenFader fader;
        Transform patientSeat, colleagueSeat;
        Vector3 patientSeatPoint, colleagueSeatPoint; // centrul scaunului, pe podea
        Vector3 colleagueKeyboard;
        Vector3 patientForward, colleagueForward; // directia spre birou, pentru fiecare
        GameObject emailScreen;
        Text screenTitle, screenBody, screenHint;
        Image screenHeader;
        AudioSource colleagueTyping;
        AudioSource colleagueVoice;
        Transform colleague;
        Animation colleagueAnimation;
        float colleagueTurn; // cu cate grade e rotita acum colega pe scaun
        Transform boss;
        Animation bossAnimation;
        string bossClip;       // animatia pe care o face acum seful
        Transform bossFolder;  // dosarul din mana lui (obiect separat in Sef.fbx)
        AudioSource bossSteps;
        AudioSource bossVoice;
        Vector3 bossSeatPoint, bossForward;
        Vector3 bossBesideDesk, bossPastDesk, bossStandPoint; // drumul sefului de la biroul lui pana la pacient
        int bossChoice; // ce a ales pacientul in faza 2 (de la 1), pentru faza 3

        IEnumerator Start()
        {
            rig = FindAnyObjectByType<OVRCameraRig>();
            fader = ScreenFader.Create(rig.centerEyeAnchor);
            fader.Set(1f); // incepem cu ecranul negru

            SetupModel();
            SetupLights();
            CreateScreen();
            SetupSounds();
            SetupColleague();
            SetupBoss();

            while (!panel.IsReady()) yield return null;
            yield return new WaitForSeconds(0.6f);

            PlaceRig(PatientEyes(), patientForward); // pe scaun, cu fata spre monitor
            yield return fader.FadeTo(0f, 1.5f);

            yield return Phase0();
            yield return Phase1();
            yield return Phase2();
            yield return Finish();
        }

        // salveaza rezultatele, multumeste pacientului si revine la meniu
        IEnumerator Finish()
        {
            panel.FinishExternalSession(); // salveaza rezultatele (JSON)
            yield return panel.ShowNotice(OutroKey, OutroTitle, OutroBody, OutroHint);
            yield return fader.FadeTo(1f, 2f);

            Debug.Log("Biroul: scenariul s-a incheiat.");
            ReturnToMenu.Load();
        }

        // ---------- faza 0: o zi obisnuita ----------

        IEnumerator Phase0()
        {
            panel.BeginExternalSession();
            panel.PlacePanel(patientForward);
            yield return panel.ShowNotice(IntroKey, IntroTitle, IntroBody, IntroHint);

            // pacientul trimite raportul de pe calculatorul lui
            ShowEmail(false);
            controllers.neededByScenario = true; // aici se apasa tragaciul fara panou
            yield return new WaitForSeconds(0.5f);
            while (!TriggerPressed()) yield return null;
            controllers.neededByScenario = false;
            PlaySound(mailSentClip, screenTitle.transform.position);
            ShowEmail(true);
            yield return new WaitForSeconds(2f);
            emailScreen.SetActive(false); // fereastra de mail se inchide

            // colega se opreste din scris si se intoarce spre pacient
            yield return ColleagueTalks(0);
            yield return new WaitForSeconds(3f);

            // o vreme nu se intampla nimic: biroul, tastatura colegei, un telefon in departare
            PlaySound(phoneClip, FarAway());
            yield return new WaitForSeconds(3.5f);
            PlaySound(phoneClip, FarAway());
            yield return new WaitForSeconds(4f);

            panel.PlacePanel(patientForward);
            yield return panel.AskQuestionById("BIROU-LOC");

            Debug.Log("Biroul: faza 0 s-a terminat.");
        }

        // ---------- faza 1: seful a citit raportul ----------

        IEnumerator Phase1()
        {
            yield return new WaitForSeconds(4f);

            // seful loveste biroul cu palma si se ridica brusc
            PlaySound(deskBangClip, bossSeatPoint + Vector3.up * 0.8f);
            BossAnimate("StandUp", 0.15f);
            yield return new WaitForSeconds(0.6f);
            StartCoroutine(RollBossChair(-BossChairRoll, 0.8f)); // impinge scaunul in spate cand se ridica

            // Ioana se opreste din scris si se uita la sef
            colleagueTyping.Stop();
            ColleagueAnimate("SitIdle");
            yield return new WaitForSeconds(0.4f);

            // Ioana ii sopteste ceva pacientului, iar seful porneste spre el dupa ce s-a ridicat de tot
            Coroutine whisper = StartCoroutine(ColleagueTalks(1, false, 0.55f));
            yield return new WaitForSeconds(0.9f);
            yield return BossWalksToPatient();
            yield return whisper;
            yield return new WaitForSeconds(2.5f); // seful sta si se uita fix la pacient, nu spune nimic

            panel.PlacePanel(patientForward);
            yield return panel.AskQuestionById("BIROU-STARE");

            Debug.Log("Biroul: faza 1 s-a terminat.");
        }

        // ---------- faza 2: seful tipa la pacient ----------

        IEnumerator Phase2()
        {
            if (boss == null) yield break; // fara modelul sefului nu are cine sa tipe
            yield return new WaitForSeconds(1f);

            // "Ce e asta?!": ii arata dosarul pacientului si bate cu degetul in el
            BossGesture(BossLineAnimations[0]);
            yield return BossSays(bossLineRecordings, 0, BossKeyPrefix + 1);

            // tranteste dosarul pe biroul pacientului
            yield return SlamFolder();

            // tipa, la fiecare replica cu alte gesturi
            for (int i = 1; i < BossLines.Length; i++)
            {
                BossGesture(BossLineAnimations[i]);
                yield return BossSays(bossLineRecordings, i, BossKeyPrefix + (i + 1));
                yield return new WaitForSeconds(0.6f);
            }

            // seful asteapta un raspuns, cu bratele incrucisate
            BossAnimate("ArmsCrossed", 0.5f);
            yield return new WaitForSeconds(0.8f);

            panel.PlacePanel(patientForward);
            yield return panel.AskChoice(BossChoiceKey, BossChoiceQuestion, BossChoiceOptions, BossRiskyChoice);
            bossChoice = panel.Result.choices[panel.Result.choices.Count - 1].choice;
            yield return new WaitForSeconds(0.5f);

            // daca pacientul o arata pe Ioana: seful se uita scurt la ea, ea se intoarce speriata spre pacient
            if (bossChoice == BlameColleagueChoice)
            {
                Vector3 towardPatient = PatientEyes() - boss.position;
                yield return TurnBoss(colleagueSeatPoint - boss.position, 0.5f);
                yield return SwivelColleague(AngleTowardPatient() * 0.5f, 0.6f);
                yield return new WaitForSeconds(1.2f);
                yield return TurnBoss(towardPatient, 0.4f);
            }

            BossGesture(BossReactionAnimations[bossChoice - 1]);
            yield return BossSays(bossReactionRecordings, bossChoice - 1, BossReactionKeyPrefix + bossChoice);
            yield return new WaitForSeconds(0.8f);

            // seful pleaca inapoi la biroul lui si se aseaza; Ioana se intoarce cu fata la monitor
            if (colleagueTurn != 0f) StartCoroutine(SwivelColleague(0f, 1.2f));
            yield return BossWalksBack();
            yield return new WaitForSeconds(1.5f);

            panel.PlacePanel(patientForward);
            yield return panel.AskQuestionById("BIROU-FURIE");
            yield return panel.AskQuestionById("BIROU-DECIZIE");

            Debug.Log("Biroul: faza 2 s-a terminat (alegerea " + bossChoice + ").");
        }

        // seful tranteste dosarul pe biroul pacientului si il lasa acolo; sunetul vine exact cand dosarul atinge biroul
        IEnumerator SlamFolder()
        {
            BossAnimate("SlamFolder", 0.2f);
            yield return new WaitForSeconds(SlamHitSeconds);

            if (bossFolder != null)
            {
                // pe birou ramane o copie, iar dosarul din mana dispare (pe acela animatia l-ar misca in continuare)
                Transform folder = Instantiate(bossFolder, bossFolder.position, bossFolder.rotation);
                folder.localScale = bossFolder.lossyScale;
                folder.name = "Dosar pe birou";
                bossFolder.gameObject.SetActive(false);

                // il asezam exact pe tablia biroului
                float deskTop = FindPart(patientDesk).GetComponent<Renderer>().bounds.max.y;
                float folderBottom = folder.GetComponent<Renderer>().bounds.min.y;
                folder.position += Vector3.up * (deskTop - folderBottom);
                PlaySound(folderSlamClip, folder.position);
            }

            // restul animatiei: se sprijina pe birou, apoi se ridica
            yield return new WaitForSeconds(bossAnimation["SlamFolder"].length - SlamHitSeconds);
        }

        // ---------- seful ----------

        // seful iese de dupa biroul lui si vine pana in fata biroului pacientului
        IEnumerator BossWalksToPatient()
        {
            if (boss == null) yield break;

            // partea in care se opreste: in lateral fata de pacient, opus colegei (ca sa nu fie ascuns de monitorul ei)
            Vector3 side = Vector3.Cross(Vector3.up, patientForward);
            if (Vector3.Dot(colleagueSeatPoint - patientSeatPoint, side) > 0f) side = -side;
            bossStandPoint = patientSeatPoint + patientForward * bossStandDistance + side * bossSideOffset;

            // ocoleste biroul lui pe partea dinspre pacient: intai pe langa capatul biroului, apoi drept spre pacient.
            // Masuram unde se termina biroul, ca sa treaca pe langa el cu tot cu umeri si brate
            Vector3 bossSide = Vector3.Cross(Vector3.up, bossForward);
            if (Vector3.Dot(bossStandPoint - bossSeatPoint, bossSide) < 0f) bossSide = -bossSide;
            Transform desk = FindPart(bossDesk);
            float aside = EdgeDistance(desk, bossSeatPoint, bossSide) + BossClearance;
            float ahead = EdgeDistance(desk, bossSeatPoint, bossForward) + BossClearance;
            bossBesideDesk = bossSeatPoint + bossSide * aside - bossForward * 0.2f; // putin in spate, sa nu atinga blatul
            bossPastDesk = bossSeatPoint + bossSide * aside + bossForward * ahead;

            BossAnimate("Walk", 0.4f);
            bossAnimation["Walk"].speed = bossWalkSpeed / WalkClipSpeed;
            yield return WalkBoss(bossBesideDesk, bossPastDesk, bossStandPoint);

            BossAnimate("AngryStand", 0.5f);
            yield return TurnBoss(PatientEyes() - boss.position, 0.5f);
        }

        // seful se intoarce pe acelasi drum la biroul lui si se aseaza din nou pe scaun
        IEnumerator BossWalksBack()
        {
            if (boss == null) yield break;

            BossAnimate("Walk", 0.4f);
            bossAnimation["Walk"].speed = bossWalkSpeed / WalkClipSpeed;
            yield return WalkBoss(bossPastDesk, bossBesideDesk, bossSeatPoint);

            // cu fata spre biroul lui, apoi se aseaza si ramane cu mainile pe birou
            BossAnimate("AngryStand", 0.3f);
            yield return TurnBoss(bossForward, 0.6f);
            BossAnimate("SitDown", 0.3f);
            StartCoroutine(RollBossChair(BossChairRoll, 0.8f)); // trage scaunul sub el
            yield return new WaitForSeconds(bossAnimation["SitDown"].length);
            BossAnimate("SitIdle", 0.4f);
        }

        // seful merge prin punctele date, pe rand, cu pasi care se aud; la colturi se intoarce din mers
        IEnumerator WalkBoss(params Vector3[] points)
        {
            yield return TurnBoss(points[0] - boss.position, 0.3f);

            float stepEvery = WalkStepSeconds * WalkClipSpeed / bossWalkSpeed;
            float nextStep = 0f;
            foreach (Vector3 point in points)
            {
                Vector3 target = point;
                target.y = boss.position.y;
                while (Vector3.Distance(boss.position, target) > 0.02f)
                {
                    Quaternion facing = Quaternion.LookRotation(target - boss.position) * FacingFix;
                    boss.rotation = Quaternion.RotateTowards(boss.rotation, facing, BossTurnSpeed * Time.deltaTime);
                    boss.position = Vector3.MoveTowards(boss.position, target, bossWalkSpeed * Time.deltaTime);

                    nextStep -= Time.deltaTime;
                    if (nextStep <= 0f)
                    {
                        bossSteps.pitch = Random.Range(0.9f, 1.1f);
                        bossSteps.PlayOneShot(footstepClip);
                        nextStep = stepEvery;
                    }
                    yield return null;
                }
            }
        }

        // cat e de la un punct pana la marginea unui obiect, pe directia data
        static float EdgeDistance(Transform part, Vector3 from, Vector3 direction)
        {
            float farthest = 0f;
            foreach (Renderer r in part.GetComponentsInChildren<Renderer>())
            {
                Vector3 size = r.bounds.extents;
                float halfSize = Mathf.Abs(direction.x) * size.x + Mathf.Abs(direction.z) * size.z;
                farthest = Mathf.Max(farthest, Vector3.Dot(r.bounds.center - from, direction) + halfSize);
            }
            return farthest;
        }

        // scaunul sefului aluneca spre birou (distanta pozitiva) sau inapoi (negativa)
        IEnumerator RollBossChair(float distance, float seconds)
        {
            Transform chair = FindPart(bossChair);
            Vector3 start = chair.position;
            Vector3 end = start + bossForward * distance;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                chair.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            chair.position = end;
        }

        IEnumerator TurnBoss(Vector3 direction, float seconds)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) yield break;
            Quaternion start = boss.rotation;
            Quaternion end = Quaternion.LookRotation(direction) * FacingFix;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                boss.rotation = Quaternion.Slerp(start, end, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            boss.rotation = end;
        }

        void BossAnimate(string clipName, float fadeSeconds)
        {
            if (bossAnimation == null) return;
            if (bossAnimation[clipName] == null)
            {
                Debug.LogWarning("Seful nu are animatia " + clipName);
                return;
            }
            bossAnimation.CrossFade(clipName, fadeSeconds);
            bossClip = clipName;
        }

        // un gest facut o singura data; cand se termina, seful revine la pozitia de asteptare
        void BossGesture(string clipName)
        {
            BossAnimate(clipName, 0.4f);
            StartCoroutine(RestAfterGesture(clipName));
        }

        IEnumerator RestAfterGesture(string clipName)
        {
            if (bossAnimation == null || bossAnimation[clipName] == null) yield break;
            yield return new WaitForSeconds(bossAnimation[clipName].length - GestureFade);
            if (bossClip == clipName) // intre timp poate a inceput alt gest
                BossAnimate("AngryStand", GestureFade);
        }

        // reda o replica a sefului si asteapta sa se termine.
        // Foloseste inregistrarea daca exista, altfel vocea generata cu Piper.
        IEnumerator BossSays(AudioClip[] recordings, int index, string key)
        {
            AudioClip clip;
            bool isRecording = recordings != null && index < recordings.Length && recordings[index] != null;
            if (isRecording)
                clip = recordings[index];
            else
                clip = Resources.Load<AudioClip>("Narration/Birou/" + key);

            if (clip == null)
            {
                Debug.LogWarning("Lipseste vocea sefului pentru " + key + ". Rulati PsyEval > Genereaza vocea.");
                yield return new WaitForSeconds(2f);
                yield break;
            }

            // vocea Piper e aceeasi ca a naratorului: o facem mai grava, ca sa sune a alt om
            bossVoice.pitch = isRecording ? 1f : 0.9f;
            bossVoice.clip = clip;
            bossVoice.Play();
            while (bossVoice.isPlaying) yield return null;
        }

        // ---------- colega ----------

        // colega se roteste pe scaun spre pacient, spune replica, apoi se intoarce spre biroul ei.
        // backToWork = se apuca din nou de scris; volume = cat de tare vorbeste (mai incet = soapta)
        IEnumerator ColleagueTalks(int line, bool backToWork = true, float volume = 1f)
        {
            colleagueTyping.Stop();
            ColleagueAnimate("SitIdle");
            yield return new WaitForSeconds(0.4f);

            ColleagueAnimate("SitTalk");
            yield return SwivelColleague(AngleTowardPatient(), 0.9f);
            colleagueVoice.volume = colleagueVolume * volume;
            yield return ColleagueSays(line);
            colleagueVoice.volume = colleagueVolume;
            yield return new WaitForSeconds(0.5f);

            ColleagueAnimate("SitIdle");
            yield return SwivelColleague(0f, 0.9f);
            if (backToWork)
            {
                ColleagueAnimate("SitTyping");
                colleagueTyping.Play();
            }
        }

        // reda o replica a colegei si asteapta sa se termine.
        // Foloseste inregistrarea daca exista, altfel vocea generata cu Piper.
        IEnumerator ColleagueSays(int index)
        {
            AudioClip clip;
            bool isRecording = colleagueRecordings != null && index < colleagueRecordings.Length && colleagueRecordings[index] != null;
            if (isRecording)
                clip = colleagueRecordings[index];
            else
                clip = Resources.Load<AudioClip>("Narration/Birou/" + ColleagueKeyPrefix + (index + 1));

            if (clip == null)
            {
                Debug.LogWarning("Lipseste vocea colegei pentru replica " + (index + 1) + ". Rulati PsyEval > Genereaza vocea.");
                yield return new WaitForSeconds(2f);
                yield break;
            }

            // vocea Piper e de barbat: o facem putin mai inalta pana avem inregistrarea
            colleagueVoice.pitch = isRecording ? 1f : 1.1f;
            colleagueVoice.clip = clip;
            colleagueVoice.Play();
            while (colleagueVoice.isPlaying) yield return null;
        }

        void ColleagueAnimate(string clipName)
        {
            if (colleagueAnimation == null) return;
            if (colleagueAnimation[clipName] == null)
            {
                Debug.LogWarning("Colega nu are animatia " + clipName);
                return;
            }
            colleagueAnimation.CrossFade(clipName, 0.5f);
        }

        // roteste colega impreuna cu scaunul ei (scaun de birou, pivotant) pana la unghiul dat
        IEnumerator SwivelColleague(float targetAngle, float seconds)
        {
            float startAngle = colleagueTurn;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetColleagueTurn(Mathf.Lerp(startAngle, targetAngle, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            SetColleagueTurn(targetAngle);
        }

        void SetColleagueTurn(float angle)
        {
            // intai o intoarcem in jurul mijlocului scaunului, apoi o tragem in spate, cu atat mai mult cu cat e mai rotita
            float delta = angle - colleagueTurn;
            Vector3 pivot = colleagueSeatPoint - colleagueForward * RollBack(colleagueTurn);
            Vector3 roll = colleagueForward * (RollBack(colleagueTurn) - RollBack(angle));
            colleagueSeat.RotateAround(pivot, Vector3.up, delta);
            colleagueSeat.position += roll;
            if (colleague != null)
            {
                colleague.RotateAround(pivot, Vector3.up, delta);
                colleague.position += roll;
            }
            colleagueTurn = angle;
        }

        static float RollBack(float angle)
        {
            return ColleagueRollBack * Mathf.Abs(angle) / ColleagueMaxTurn;
        }

        // cu cate grade trebuie sa se roteasca colega ca sa fie cu fata la pacient (cel mult ColleagueMaxTurn)
        float AngleTowardPatient()
        {
            Vector3 toPatient = PatientEyes() - colleagueSeatPoint;
            toPatient.y = 0f;
            float angle = Vector3.SignedAngle(colleagueForward, toPatient, Vector3.up);
            return Mathf.Clamp(angle, -ColleagueMaxTurn, ColleagueMaxTurn);
        }

        // ---------- monitorul pacientului ----------

        void ShowEmail(bool sent)
        {
            screenHeader.color = sent ? new Color(0.2f, 0.55f, 0.3f) : new Color(0.2f, 0.38f, 0.6f);
            screenTitle.text = sent ? "Mesaj trimis" : "Mesaj nou";
            screenBody.text = "Către: dl. Marin (director)\n" +
                              "Subiect: Raport lunar – vânzări\n" +
                              "Atașament: raport_lunar.xlsx";
            screenHint.text = sent ? "Raportul a fost trimis." : "Apăsați trăgaciul pentru a trimite raportul";
            screenHint.color = sent ? new Color(0.2f, 0.55f, 0.3f) : new Color(0.2f, 0.38f, 0.6f);
        }

        void CreateScreen()
        {
            // textul sta chiar pe ecranul monitorului, putin in fata lui
            GameObject screen = new GameObject("Ecran monitor");
            emailScreen = screen;
            screen.transform.position = ScreenCenter(FindPart(patientComputer)) - patientForward * ScreenGap;
            screen.transform.rotation = Quaternion.LookRotation(patientForward); // textul se citeste dinspre pacient

            Canvas canvas = screen.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            screen.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            RectTransform rect = screen.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(540f, 300f);
            rect.localScale = Vector3.one * 0.00092f; // ~500 x 275 mm, putin mai mic decat ecranul (58 x 33 cm)

            Image background = CreateImage(screen.transform, "Fundal", new Vector2(540f, 300f), Vector2.zero, new Color(0.96f, 0.96f, 0.97f));
            background.raycastTarget = false;
            screenHeader = CreateImage(screen.transform, "Bara", new Vector2(540f, 56f), new Vector2(0f, 122f), Color.white);

            screenTitle = CreateText(screen.transform, "Titlu", new Vector2(500f, 56f), new Vector2(0f, 122f), 30, Color.white);
            screenTitle.fontStyle = FontStyle.Bold;
            screenBody = CreateText(screen.transform, "Mesaj", new Vector2(500f, 130f), new Vector2(0f, 20f), 24, new Color(0.15f, 0.15f, 0.17f));
            screenHint = CreateText(screen.transform, "Indicatie", new Vector2(500f, 60f), new Vector2(0f, -105f), 24, Color.black);
            screenHint.fontStyle = FontStyle.Bold;

            screenHeader.color = new Color(0.2f, 0.38f, 0.6f);
            screenTitle.text = "Mesaje";
            screenBody.text = "";
            screenHint.text = "";
        }

        static Image CreateImage(Transform parent, string name, Vector2 size, Vector2 position, Color color)
        {
            Image image = new GameObject(name).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            image.color = color;
            return image;
        }

        static Text CreateText(Transform parent, string name, Vector2 size, Vector2 position, int fontSize, Color color)
        {
            Text text = new GameObject(name).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.rectTransform.sizeDelta = size;
            text.rectTransform.anchoredPosition = position;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = color;
            return text;
        }

        // ---------- ajutatoare ----------

        Vector3 PatientEyes()
        {
            return patientSeatPoint + Vector3.up * seatedEyeHeight;
        }

        // un punct departe, in spatele pacientului (de acolo suna telefoanele)
        Vector3 FarAway()
        {
            return patientSeatPoint - patientForward * 6f + Vector3.Cross(Vector3.up, patientForward) * 3f + Vector3.up * 0.8f;
        }

        // muta pacientul: ochii in punctul dat, privind in directia data
        void PlaceRig(Vector3 eyes, Vector3 direction)
        {
            Transform head = rig.centerEyeAnchor;

            // capul poate fi deja intors fata de rig, asa ca rotim rig-ul cu diferenta
            float headTurn = head.localEulerAngles.y;
            rig.transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, -headTurn, 0f);

            // la fel si cu pozitia: scadem unde e capul fata de rig, ca ochii sa ajunga exact in punctul dat
            Vector3 headOffset = head.position - rig.transform.position;
            rig.transform.position = eyes - headOffset;
        }

        void PlaySound(AudioClip clip, Vector3 position)
        {
            AudioSource.PlayClipAtPoint(clip, position, effectsVolume);
        }

        // trăgaciul de pe oricare controller (sau Space / Enter, ca sa se poata testa fara casca)
        static bool TriggerPressed()
        {
            return OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch)
                || OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch)
                || Input.GetKeyDown(KeyCode.Space)
                || Input.GetKeyDown(KeyCode.Return);
        }

        // cauta un obiect dupa nume oriunde in modelul biroului
        Transform FindPart(string partName)
        {
            foreach (Transform t in officeModel.GetComponentsInChildren<Transform>(true))
                if (t.name == partName) return t;
            Debug.LogWarning("Nu gasesc " + partName + " in modelul biroului.");
            return null;
        }

        static Transform FindChild(Transform root, string childName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
                if (t.name == childName) return t;
            return null;
        }

        // directia dinspre scaun spre birou (orizontala)
        static Vector3 TowardDesk(Transform chair, Transform desk)
        {
            Vector3 direction = desk.position - chair.position;
            direction.y = 0f;
            return direction.normalized;
        }

        // ---------- pregatirea scenei ----------

        void SetupModel()
        {
            // fisierul FBX poate veni cu o camera sau lumini, care ar incurca scena VR
            foreach (Camera c in officeModel.GetComponentsInChildren<Camera>(true))
                c.gameObject.SetActive(false);
            foreach (Light l in officeModel.GetComponentsInChildren<Light>(true))
                l.gameObject.SetActive(false);

            // scaunele se trag mai aproape de birouri (in model sunt departe, la mijlocul culoarului)
            patientSeat = FindPart(patientChair);
            patientForward = TowardDesk(patientSeat, FindPart(patientDesk));
            MoveChair(patientSeat, FloorCenter(patientSeat) + patientForward * patientChairPull);
            patientSeatPoint = FloorCenter(patientSeat);

            // scaunul colegei: exact cat trebuie ca mainile ei (din animatie) sa ajunga pe tastatura
            colleagueSeat = FindPart(colleagueChair);
            colleagueForward = TowardDesk(colleagueSeat, FindPart(colleagueDesk));
            colleagueKeyboard = ScreenCenter(FindPart(colleagueComputer)) - colleagueForward * KeyboardFromScreen;
            Vector3 seat = colleagueKeyboard - colleagueForward * HandReach;
            seat.y = FloorCenter(colleagueSeat).y;
            MoveChair(colleagueSeat, seat);
            colleagueSeatPoint = seat;

            HideFrontRow();
        }

        // ascunde randul de birouri din fata pacientului (birouri, scaune, calculatoare, separatoare),
        // ca pacientul sa fie in primul rand si sa vada liber pana la biroul sefului
        void HideFrontRow()
        {
            Bounds desk = FindPart(patientDesk).GetComponent<Renderer>().bounds;
            float halfDepth = Mathf.Abs(patientForward.x) * desk.extents.x + Mathf.Abs(patientForward.z) * desk.extents.z;
            string[] furniture = { "Desk_", "Chair_", "Computer_", "Pedestal_", "Lamp_", "Screen_" };

            foreach (Renderer r in officeModel.GetComponentsInChildren<Renderer>(true))
            {
                bool isFurniture = false;
                foreach (string prefix in furniture)
                    if (r.name.StartsWith(prefix)) isFurniture = true;
                if (!isFurniture || r.name.EndsWith("_Boss") || r.name == "Chair_Visitor") continue;

                // cat de departe e, in fata pacientului, fata de mijlocul biroului lui
                float ahead = Vector3.Dot(r.bounds.center - desk.center, patientForward);
                if (ahead > halfDepth - 0.05f && ahead < halfDepth + 1.6f)
                    r.gameObject.SetActive(false);
            }
        }

        // muta scaunul (doar pe orizontala) ca centrul lui sa ajunga in punctul dat
        static void MoveChair(Transform chair, Vector3 point)
        {
            Vector3 move = point - FloorCenter(chair);
            move.y = 0f;
            chair.position += move;
        }

        // centrul unui obiect, la nivelul podelei (dupa forma lui, nu dupa pivot, care in FBX poate fi oriunde)
        static Vector3 FloorCenter(Transform part)
        {
            Bounds bounds = part.GetComponent<Renderer>().bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        // centrul ecranului unui calculator: partea din model care are materialul "M_Display"
        static Vector3 ScreenCenter(Transform computer)
        {
            MeshRenderer renderer = computer.GetComponent<MeshRenderer>();
            Mesh mesh = computer.GetComponent<MeshFilter>().sharedMesh;
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length && i < mesh.subMeshCount; i++)
            {
                if (materials[i] != null && materials[i].name.Contains("Display"))
                {
                    // fiecare material are bucata lui de mesh (submesh), cu propriile margini
                    Bounds screen = mesh.GetSubMesh(i).bounds;
                    return computer.TransformPoint(screen.center);
                }
            }
            Debug.LogWarning("Nu gasesc ecranul (materialul M_Display) la " + computer.name);
            return renderer.bounds.center;
        }

        // aprindem lampile din tavan cele mai apropiate de pacient
        void SetupLights()
        {
            var lamps = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in officeModel.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("PendantLight")) lamps.Add(t);
            lamps.Sort((a, b) => Vector3.Distance(a.position, patientSeatPoint)
                                 .CompareTo(Vector3.Distance(b.position, patientSeatPoint)));

            for (int i = 0; i < Mathf.Min(ceilingLights, lamps.Count); i++)
            {
                GameObject lightObject = new GameObject("Lumina tavan " + (i + 1));
                lightObject.transform.position = lamps[i].position + Vector3.down * 0.2f;
                Light lamp = lightObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 6f;
                lamp.intensity = 1.1f;
                lamp.color = new Color(1f, 0.97f, 0.92f);
            }
        }

        void SetupSounds()
        {
            if (typingClip == null) typingClip = OfficeSounds.Typing();
            if (phoneClip == null) phoneClip = OfficeSounds.PhoneRing();
            if (mailSentClip == null) mailSentClip = OfficeSounds.MailSent();
            if (footstepClip == null) footstepClip = OfficeSounds.Footstep();
            if (deskBangClip == null) deskBangClip = OfficeSounds.DeskBang();
            if (folderSlamClip == null) folderSlamClip = OfficeSounds.FolderSlam();

            // tastatura colegei
            GameObject typingObject = new GameObject("Tastatura colega");
            typingObject.transform.position = colleagueKeyboard;
            colleagueTyping = typingObject.AddComponent<AudioSource>();
            colleagueTyping.clip = typingClip;
            colleagueTyping.loop = true;
            colleagueTyping.spatialBlend = 1f;
            colleagueTyping.minDistance = 0.6f;
            colleagueTyping.volume = typingVolume;
            colleagueTyping.Play();
        }

        void SetupColleague()
        {
            Vector3 seat = colleagueSeatPoint + Vector3.up * colleagueSeatOffset;
            Transform voicePoint;
            if (colleagueModel != null)
            {
                colleague = Instantiate(colleagueModel, seat, Quaternion.LookRotation(colleagueForward) * FacingFix).transform;
                colleague.name = "Colega (Ioana)";
                colleagueAnimation = colleague.GetComponentInChildren<Animation>();
                if (colleagueAnimation != null)
                {
                    foreach (AnimationState state in colleagueAnimation)
                        state.wrapMode = WrapMode.Loop;
                    colleagueAnimation.Play("SitTyping");
                }
                voicePoint = FindChild(colleague, "Head");
                if (voicePoint == null) voicePoint = colleague;
            }
            else
            {
                // fara model: doar vocea, la inaltimea capului (pe scaun)
                voicePoint = new GameObject("Colega (voce)").transform;
                voicePoint.position = seat + Vector3.up * 1.2f;
            }

            // vocea colegei: sunet 3D, vine din capul ei
            colleagueVoice = voicePoint.gameObject.AddComponent<AudioSource>();
            colleagueVoice.playOnAwake = false;
            colleagueVoice.spatialBlend = 1f;
            colleagueVoice.minDistance = 1f;
            colleagueVoice.volume = colleagueVolume;
            if (colleague != null) TalkingMouth.Add(colleague, colleagueVoice);
        }

        // seful sta la biroul lui si citeste raportul (de la inceputul scenei, se vede in departare)
        void SetupBoss()
        {
            // biroul sefului se muta mai aproape de pacient si putin intr-o parte (opus colegei),
            // ca pacientul sa-l vada pe langa monitorul lui
            Vector3 side = Vector3.Cross(Vector3.up, patientForward);
            if (Vector3.Dot(colleagueSeatPoint - patientSeatPoint, side) > 0f) side = -side;
            Transform bossDeskPart = FindPart(bossDesk);
            Vector3 fromPatient = FloorCenter(bossDeskPart) - patientSeatPoint;
            float deskAhead = Vector3.Dot(fromPatient, patientForward);
            float deskAside = Vector3.Dot(fromPatient, side);
            Vector3 move = patientForward * (bossDeskDistance - deskAhead) + side * (bossDeskSideOffset - deskAside);
            foreach (string part in bossOfficeParts)
            {
                Transform t = FindPart(part);
                if (t != null) t.position += move;
            }

            // monitorul sefului e intors spre el, deci cu spatele la pacient si l-ar ascunde:
            // il mutam la capatul biroului mai departat de pacient, iar lampa de acolo trece la celalalt capat
            Transform bossScreen = FindPart(bossComputer);
            if (bossScreen != null) bossScreen.position += side * 0.8f;
            Transform bossLamp = FindPart("Lamp_Boss");
            if (bossLamp != null) bossLamp.position -= side * 1.6f;

            Transform chair = FindPart(bossChair);
            bossForward = TowardDesk(chair, FindPart(bossDesk));
            bossSeatPoint = FloorCenter(chair) + bossForward * BossSeatPull;
            MoveChair(chair, bossSeatPoint);

            if (bossModel == null) return;
            boss = Instantiate(bossModel, bossSeatPoint, Quaternion.LookRotation(bossForward) * FacingFix).transform;
            boss.name = "Seful";
            bossAnimation = boss.GetComponentInChildren<Animation>();
            if (bossAnimation != null)
            {
                foreach (AnimationState state in bossAnimation)
                    state.wrapMode = WrapMode.Loop;
                foreach (string clipName in BossOneShotAnimations)
                    bossAnimation[clipName].wrapMode = WrapMode.ClampForever; // la sfarsit ramane in ultima pozitie
                bossAnimation.Play("SitReading");
            }

            bossFolder = FindChild(boss, "Dosar");

            // pasii lui: sunet 3D care merge odata cu el
            bossSteps = boss.gameObject.AddComponent<AudioSource>();
            bossSteps.playOnAwake = false;
            bossSteps.spatialBlend = 1f;
            bossSteps.minDistance = 1.5f;
            bossSteps.volume = effectsVolume;

            // vocea lui: sunet 3D, vine din capul lui
            Transform head = FindChild(boss, "Head");
            bossVoice = (head != null ? head : boss).gameObject.AddComponent<AudioSource>();
            bossVoice.playOnAwake = false;
            bossVoice.spatialBlend = 1f;
            bossVoice.minDistance = 1.5f;
            bossVoice.volume = bossVolume;
            TalkingMouth.Add(boss, bossVoice);
        }
    }
}
