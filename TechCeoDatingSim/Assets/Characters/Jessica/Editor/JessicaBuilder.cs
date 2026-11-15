using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TechCeoDatingSim.DateScene;
using TechCeoDatingSim.DateScene.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TechCeoDatingSim.Jessica.EditorTools
{
    /// <summary>
    /// Turns jessica_dialogue.json into the team's own date files, and makes Jessica's date scene:
    /// a copy of the restaurant scene with her conversation, phone, purse, model and ending.
    /// The team's original scene and code are never changed. Run it again after editing the JSON
    /// or after the team updates the restaurant scene.
    /// Menu: Tech CEO Dating Sim > Jessica > Build Jessica.
    /// Command line: -executeMethod TechCeoDatingSim.Jessica.EditorTools.JessicaBuilder.BuildFromCommandLine
    ///               [-jessicaShots &lt;folder&gt;] (also saves two screenshots of her there)
    /// </summary>
    public static class JessicaBuilder
    {
        const string k_Root = "Assets/Characters/Jessica";
        const string k_Generated = k_Root + "/Generated";
        const string k_PropFolder = k_Generated + "/Purse Props";
        const string k_PictureFolder = k_Generated + "/Phone Pictures";
        const string k_ConversationPath = k_Generated + "/Jessica - First Date.asset";
        const string k_PhonePath = k_Generated + "/Jessica - Phone.asset";
        public const string ScenePath = k_Generated + "/Jessica Date.unity";
        const string k_BaseScene = "Assets/Scenes/Restaurant/FirstSceneRestarurant.unity";
        const string k_TitleScene = "Assets/Scenes/Title/TitleScene.unity";
        const int k_TitleButton = 1; // the title screen's SECOND DATE button (Jessica is character 2)
        const string k_ModelFolder = "Assets/Low Poly People";
        const string k_FontResource = "Fonts & Materials/LiberationSans SDF - Fallback";
        const string k_Log = "[Jessica build] ";

        // ------------------------------------------------------------------ entry points

        /// <summary>Where the menu writes its report, screenshots and test results (not part of the game).</summary>
        public const string ReportFolder = "Logs/JessicaBuild";

        [MenuItem("Tech CEO Dating Sim/Jessica/Build Jessica (files + date scene)")]
        static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(ReportFolder);
            string reportPath = Path.Combine(ReportFolder, "report.txt");
            List<string> report = new List<string>();
            Application.LogCallback capture = (message, stack, type) =>
            {
                if (message.StartsWith(k_Log)) report.Add(message.Substring(k_Log.Length));
            };
            List<string> problems = new List<string>();
            Application.logMessageReceived += capture;
            try
            {
                Build(problems);
                Verify(problems);
                Screenshots(ReportFolder);
            }
            catch (Exception e)
            {
                problems.Add("Crashed: " + e);
                Debug.LogException(e);
            }
            finally
            {
                Application.logMessageReceived -= capture;
            }
            foreach (string p in problems) report.Add("PROBLEM: " + p);
            report.Add(problems.Count == 0 ? "RESULT: OK" : "RESULT: " + problems.Count + " problem(s)");
            report.Add("Built at " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            File.WriteAllLines(reportPath, report.ToArray());

            // Then run her tests and add the results to the report.
            JessicaTestRun.Start(Path.Combine(ReportFolder, "tests.txt"));

            if (problems.Count == 0)
                EditorUtility.DisplayDialog("Jessica", "Jessica is built and her date scene is open:\n" + ScenePath
                    + "\n\nHer tests are running now; the result appears in the Console.", "OK");
            else
                EditorUtility.DisplayDialog("Jessica", "Built with " + problems.Count + " problem(s). See the Console.\n\n"
                    + string.Join("\n", problems.Take(8).ToArray()), "OK");
        }

        [MenuItem("Tech CEO Dating Sim/Jessica/Open Jessica's date scene")]
        static void OpenSceneMenu()
        {
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Jessica", "Her scene isn't built yet. Use Build Jessica first.", "OK");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        /// <summary>For batch mode. Exits Unity with 0 if everything worked, 1 if not.</summary>
        public static void BuildFromCommandLine()
        {
            List<string> problems = new List<string>();
            try
            {
                Build(problems);
                Verify(problems);
                string shots = CommandLineValue("-jessicaShots");
                if (!string.IsNullOrEmpty(shots)) Screenshots(shots);
            }
            catch (Exception e)
            {
                problems.Add("Crashed: " + e);
            }
            foreach (string p in problems) Debug.LogError(k_Log + "PROBLEM: " + p);
            Debug.Log(k_Log + (problems.Count == 0 ? "RESULT: OK" : "RESULT: " + problems.Count + " problem(s)"));
            EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------ build

        static void Build(List<string> problems)
        {
            JessicaCharacterData data = JessicaDataLoader.LoadFromResources();
            EnsureFolder(k_Generated);
            EnsureFolder(k_PropFolder);
            EnsureFolder(k_PictureFolder);
            Dictionary<string, string> pictures = BuildPictures(data, problems);

            BuildConversation(data);
            BuildPhone(data, pictures, problems);
            Dictionary<string, string> props = BuildProps(data);
            AssetDatabase.SaveAssets();

            AssetDatabase.Refresh();
            BuildScene(data, props, problems);
            HookUpTitleScreen(problems);
        }

        // The title screen's SECOND DATE button starts her scene, and her scene is in the game's scene list.
        static void HookUpTitleScreen(List<string> problems)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            EditorBuildSettingsScene ours = scenes.FirstOrDefault(s => s.path == ScenePath);
            if (ours == null)
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
                Debug.Log(k_Log + "Added her scene to the game's scene list (Build Settings).");
            }
            else if (!ours.enabled)
            {
                ours.enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            if (!File.Exists(k_TitleScene))
            {
                problems.Add("Title scene not found: " + k_TitleScene);
                return;
            }
            Scene title = EditorSceneManager.OpenScene(k_TitleScene, OpenSceneMode.Additive);
            try
            {
                TechCeoDatingSim.TitleScreen.TitleScreenController menu =
                    AllComponents<TechCeoDatingSim.TitleScreen.TitleScreenController>(title).FirstOrDefault();
                SerializedObject so = menu != null ? new SerializedObject(menu) : null;
                SerializedProperty dates = so != null ? so.FindProperty("m_Dates") : null;
                if (dates == null || dates.arraySize <= k_TitleButton)
                {
                    problems.Add("The title screen has no SECOND DATE button entry to point at her scene.");
                    return;
                }
                SerializedProperty scene = dates.GetArrayElementAtIndex(k_TitleButton).FindPropertyRelative("scene");
                string sceneName = Path.GetFileNameWithoutExtension(ScenePath);
                if (scene.stringValue != sceneName)
                {
                    Debug.Log(k_Log + "Title screen SECOND DATE button: \"" + scene.stringValue + "\" -> \"" + sceneName + "\".");
                    scene.stringValue = sceneName;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(title);
                    EditorSceneManager.SaveScene(title);
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(title, true);
            }
        }

        static ConversationScript BuildConversation(JessicaCharacterData data)
        {
            ConversationScript c = LoadOrCreate<ConversationScript>(k_ConversationPath);
            c.characterName = FirstName(data.profile.name);
            c.identity = data.isSpy ? "Spy" : "Innocent";
            c.coverIdentity = data.profile.name + ", " + Lower(data.profile.occupation) + ". (True: she is not a spy.)";
            c.personality = string.Join(", ", data.profile.personality.ToArray());
            c.goal = data.profile.playerObjective;
            c.angerPerPoint = data.game != null && data.game.angerPerPoint > 0f ? data.game.angerPerPoint : 0.1f;

            c.nodes = new List<ChatNode>();
            for (int i = 0; i < data.objectives.Count; i++)
            {
                JessicaObjective o = data.objectives[i];
                ChatNode node = new ChatNode();
                node.title = "Objective " + (i + 1) + ": " + o.title;
                node.openerSpeaker = o.opening.IsPlayer ? ChatSpeaker.You : ChatSpeaker.Her;
                node.opener = o.opening.text;
                node.choices = new List<ChatChoice>();
                foreach (JessicaOption option in o.options)
                {
                    ChatChoice choice = new ChatChoice();
                    choice.text = option.question.text;
                    choice.reply = option.answer.text;
                    choice.outcome = option.Outcome == JessicaOutcome.Good ? ChatOutcome.Good
                        : option.Outcome == JessicaOutcome.Bad ? ChatOutcome.Bad : ChatOutcome.Neutral;
                    choice.anger = option.angerDelta;
                    choice.next = i + 1 < data.objectives.Count ? i + 1 : -1;
                    node.choices.Add(choice);
                }
                c.nodes.Add(node);
            }

            if (data.game != null)
            {
                c.breakReactions = new List<string>(data.game.breakReactions);
                if (data.game.hitReactions != null && data.game.hitReactions.Count > 0)
                    c.hitReactions = new List<string>(data.game.hitReactions);
                if (!string.IsNullOrEmpty(data.game.exitLine)) c.exitLine = data.game.exitLine;
            }
            EditorUtility.SetDirty(c);
            Debug.Log(k_Log + "Conversation: " + k_ConversationPath + " (" + c.nodes.Count + " objectives)");
            return c;
        }

        static PhoneContents BuildPhone(JessicaCharacterData data, Dictionary<string, string> pictures, List<string> problems)
        {
            PhoneContents p = LoadOrCreate<PhoneContents>(k_PhonePath);
            JessicaPhoneData src = data.evidence.phone;
            p.owner = string.IsNullOrEmpty(src.owner) ? FirstName(data.profile.name) : src.owner;

            p.threads = src.threads.Select(ToThread).ToList();
            p.instagram = src.instagram.Select(ToThread).ToList();

            p.notifications = new List<PhoneContents.Notification>();
            foreach (JessicaPhoneNotification n in src.notifications)
            {
                PhoneContents.Notification note = new PhoneContents.Notification();
                note.app = n.app;
                note.title = n.title;
                note.text = n.text;
                note.time = n.time;
                note.opens = n.opens ?? "";
                p.notifications.Add(note);
            }

            p.calendar = new List<PhoneContents.CalendarEvent>();
            foreach (JessicaCalendarEvent e in src.calendar)
            {
                PhoneContents.CalendarEvent ev = new PhoneContents.CalendarEvent();
                ev.day = e.day;
                ev.time = e.time;
                ev.title = e.title;
                ev.place = e.place;
                p.calendar.Add(ev);
            }

            p.contacts = new List<PhoneContents.Contact>();
            foreach (JessicaPhoneContact c in src.contacts)
            {
                PhoneContents.Contact contact = new PhoneContents.Contact();
                contact.name = c.name;
                contact.detail = c.detail;
                p.contacts.Add(contact);
            }

            p.notes = new List<PhoneContents.Note>();
            foreach (JessicaPhoneNote n in src.notes)
            {
                PhoneContents.Note note = new PhoneContents.Note();
                note.title = n.title;
                note.time = n.time;
                note.body = n.body;
                p.notes.Add(note);
            }

            p.emails = new List<PhoneContents.Email>();
            foreach (JessicaPhoneEmail e in src.emails)
            {
                PhoneContents.Email email = new PhoneContents.Email();
                email.from = e.from;
                email.subject = e.subject;
                email.time = e.time;
                email.body = e.body;
                p.emails.Add(email);
            }

            p.photos = new List<PhoneContents.Photo>();
            foreach (JessicaPhonePhoto ph in src.photos)
            {
                PhoneContents.Photo photo = new PhoneContents.Photo();
                photo.caption = ph.caption;
                photo.scene = ph.scene ?? "";
                string picturePath;
                if (pictures.TryGetValue(ph.id, out picturePath)) photo.image = Fresh<Texture2D>(picturePath, problems);
                Color colour;
                if (!string.IsNullOrEmpty(ph.colour) && ColorUtility.TryParseHtmlString(ph.colour, out colour)) photo.colour = colour;
                p.photos.Add(photo);
            }
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets(); // save now, while the picture links are fresh
            Debug.Log(k_Log + "Phone: " + k_PhonePath + " (" + p.notifications.Count + " notifications, " + p.threads.Count
                + " message threads, " + p.instagram.Count + " Instagram threads, " + p.emails.Count + " emails, "
                + p.calendar.Count + " calendar events, " + p.contacts.Count + " contacts, " + p.notes.Count + " notes, "
                + p.photos.Count + " photos)");
            return p;
        }

        static PhoneContents.Thread ToThread(JessicaPhoneThread t)
        {
            PhoneContents.Thread thread = new PhoneContents.Thread();
            thread.contact = t.contact;
            thread.time = t.time;
            thread.messages = t.messages.Select(m => new PhoneContents.Message(m.fromHer, m.text)).ToList();
            return thread;
        }

        // Her own phone pictures, drawn by the team's PhonePictures with her shape scripts and saved as
        // images (the team's list only has Emily's places). Returns photo id -> image path.
        static Dictionary<string, string> BuildPictures(JessicaCharacterData data, List<string> problems)
        {
            Dictionary<string, string> paths = new Dictionary<string, string>();
            List<JessicaPhonePhoto> photos = data.evidence.phone.photos.Where(ph => ph != null && !string.IsNullOrWhiteSpace(ph.picture)).ToList();
            if (photos.Count == 0) return paths;

            FieldInfo field = typeof(PhonePictures).GetField("k_Pictures", BindingFlags.NonPublic | BindingFlags.Static);
            Dictionary<string, string> scripts = field != null ? field.GetValue(null) as Dictionary<string, string> : null;
            if (scripts == null)
            {
                problems.Add("Couldn't reach the team's PhonePictures drawings (was it changed?), so her photos show plain colours.");
                return paths;
            }
            foreach (JessicaPhonePhoto ph in photos)
            {
                string key = "jessica_" + ph.id.ToLowerInvariant();
                Texture2D texture = null;
                try
                {
                    scripts[key] = ph.picture.Replace("\r", "");
                    texture = PhonePictures.Draw(key);
                }
                catch (Exception e)
                {
                    problems.Add("Photo " + ph.id + ": its picture couldn't be drawn (" + e.Message + ").");
                }
                finally
                {
                    scripts.Remove(key);
                }
                if (texture == null) continue;
                string path = k_PictureFolder + "/" + SafeFileName(ph.id) + ".png";
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.mipmapEnabled = false;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
                paths[ph.id] = path;
            }
            AssetDatabase.Refresh();
            Debug.Log(k_Log + "Phone pictures: " + paths.Count + " drawn into " + k_PictureFolder);
            return paths;
        }

        // One tiny prefab per prop (all four tampons share one). Returns purse item id -> prefab file path.
        // Paths, not objects: Unity may re-import a new file straight after it's saved, and an object
        // held from before that import is dead (assigning it to a scene saves an empty link).
        static Dictionary<string, string> BuildProps(JessicaCharacterData data)
        {
            Dictionary<string, string> byItem = new Dictionary<string, string>();
            HashSet<string> made = new HashSet<string>();
            foreach (JessicaPurseItem item in data.evidence.purse.items)
            {
                if (!JessicaPurseKinds.IsJessicaProp(item.kind)) continue;
                JessicaPurseProp.PropKind kind = (JessicaPurseProp.PropKind)Enum.Parse(typeof(JessicaPurseProp.PropKind), item.kind);
                string prefabName = kind == JessicaPurseProp.PropKind.Tampon ? "Jessica Tampon" : "Jessica " + item.label;
                string path = k_PropFolder + "/" + SafeFileName(prefabName) + ".prefab";
                if (made.Add(path))
                {
                    GameObject go = new GameObject(prefabName);
                    go.AddComponent<JessicaPurseProp>().Configure(kind, item.id);
                    PrefabUtility.SaveAsPrefabAsset(go, path);
                    UnityEngine.Object.DestroyImmediate(go);
                }
                byItem[item.id] = path;
            }
            Debug.Log(k_Log + "Purse props: " + string.Join(", ", made.Select(Path.GetFileNameWithoutExtension).ToArray()));
            return byItem;
        }

        // Loads a file fresh from disk (see BuildProps for why).
        static T Fresh<T>(string path, List<string> problems) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) problems.Add("Could not load " + path + " after making it.");
            return asset;
        }

        static void BuildScene(JessicaCharacterData data, Dictionary<string, string> props, List<string> problems)
        {
            if (!File.Exists(k_BaseScene))
                throw new Exception("The team's restaurant scene is missing: " + k_BaseScene);

            // Copy the team's scene. If her scene already exists, overwrite its contents but keep its id.
            if (File.Exists(ScenePath))
            {
                if (SceneManager.GetActiveScene().path == ScenePath)
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                File.Copy(k_BaseScene, ScenePath, true);
                AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            }
            else if (!AssetDatabase.CopyAsset(k_BaseScene, ScenePath))
            {
                throw new Exception("Could not copy " + k_BaseScene + " to " + ScenePath);
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            string name = data.profile.name, first = FirstName(name);

            // 1. Swap "Emily" for Jessica in the date systems' text (names, contact, bubbles).
            int replaced = 0;
            foreach (MonoBehaviour mb in AllComponents<MonoBehaviour>(scene))
            {
                if (!IsTeamDateScript(mb)) continue;
                SerializedObject so = new SerializedObject(mb);
                SerializedProperty it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.String || string.IsNullOrEmpty(it.stringValue)) continue;
                    string before = it.stringValue;
                    string after = before.Replace("Emily Smith", name).Replace("Emily", first);
                    if (after == before) continue;
                    it.stringValue = after;
                    replaced++;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (Transform t in AllComponents<Transform>(scene))
            {
                if (t.name.Contains("Emily")) t.name = t.name.Replace("Emily", first);
            }
            Debug.Log(k_Log + "Replaced Emily with " + first + " in " + replaced + " text field(s).");

            // 2. Her conversation and phone.
            Set<ConversationController>(scene, "m_Conversation", Fresh<ConversationScript>(k_ConversationPath, problems), problems);
            Set<DatePhone>(scene, "m_Contents", Fresh<PhoneContents>(k_PhonePath, problems), problems);

            // 3. Her purse, in order from the top.
            DateBathroomTrip trip = One<DateBathroomTrip>(scene, problems);
            if (trip != null)
            {
                SerializedObject so = new SerializedObject(trip);
                SerializedProperty list = so.FindProperty("m_PurseContents");
                List<JessicaPurseItem> items = data.evidence.purse.items;
                list.arraySize = items.Count;
                for (int i = 0; i < items.Count; i++)
                {
                    JessicaPurseItem item = items[i];
                    SerializedProperty e = list.GetArrayElementAtIndex(i);
                    bool prop = JessicaPurseKinds.IsJessicaProp(item.kind);
                    e.FindPropertyRelative("kind").intValue = prop ? (int)PurseItems.Kind.Prefab
                        : (int)(PurseItems.Kind)Enum.Parse(typeof(PurseItems.Kind), item.kind);
                    GameObject prefab = null;
                    string prefabPath;
                    if (prop && props.TryGetValue(item.id, out prefabPath)) prefab = Fresh<GameObject>(prefabPath, problems);
                    else if (prop) problems.Add("No prop prefab for purse item " + item.id);
                    e.FindPropertyRelative("prefab").objectReferenceValue = prefab;
                    e.FindPropertyRelative("text").stringValue = item.kind == "DriversLicense" ? name : (item.text ?? "");
                    e.FindPropertyRelative("mass").floatValue = MassFor(item.kind);
                    e.FindPropertyRelative("breakable").boolValue = false;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            JessicaGameData game = data.game ?? new JessicaGameData();
            if (trip != null)
            {
                SerializedObject so = new SerializedObject(trip);
                SetString(so, "m_PurseCaughtLine", game.purseCaughtLine);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 3b. Her order with the waiter, and what she says if she catches you with her phone.
            DateOrder order = One<DateOrder>(scene, problems);
            if (order != null)
            {
                SerializedObject so = new SerializedObject(order);
                SetString(so, "m_PhoneCaughtLine", game.phoneCaughtLine);
                SerializedProperty lines = so.FindProperty("m_Lines");
                if (lines != null && game.orderLines != null && game.orderLines.Count > 0)
                {
                    lines.arraySize = game.orderLines.Count;
                    for (int i = 0; i < game.orderLines.Count; i++)
                    {
                        SerializedProperty e = lines.GetArrayElementAtIndex(i);
                        e.FindPropertyRelative("speaker").intValue = game.orderLines[i].speaker == "Waiter"
                            ? (int)DateOrder.Speaker.Waiter : (int)DateOrder.Speaker.Her;
                        e.FindPropertyRelative("text").stringValue = game.orderLines[i].text;
                    }
                }
                else if (lines == null) problems.Add("DateOrder has no m_Lines (did the team rename it?).");
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 3c. The newspaper if the date goes badly.
            DateFailure failure = One<DateFailure>(scene, problems);
            if (failure != null && game.failure != null)
            {
                SerializedObject so = new SerializedObject(failure);
                SetString(so, "m_Headline", game.failure.headline);
                SetString(so, "m_Subheadline", game.failure.subheadline);
                SetString(so, "m_SecondStory", game.failure.secondStory);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 4. The CIA ending: she is innocent.
            DateEnding ending = One<DateEnding>(scene, problems);
            if (ending != null)
            {
                SerializedObject so = new SerializedObject(ending);
                so.FindProperty("m_SheIsASpy").boolValue = data.isSpy;
                JessicaEndingText text = data.game != null ? data.game.ending : null;
                if (text != null)
                {
                    SetString(so, "m_Briefing", text.briefing);
                    SetString(so, "m_WinHeadline", text.winHeadline);
                    SetString(so, "m_WinSubheadline", text.winSubheadline);
                    SetString(so, "m_LoseHeadline", text.loseHeadline);
                    SetString(so, "m_LoseSubheadline", text.loseSubheadline);
                    SetString(so, "m_LoseSecondStory", text.loseSecondStory);
                    SetString(so, "m_WinCaption", text.winCaption);
                    SetString(so, "m_LoseCaption", text.loseCaption);
                }
                SetString(so, "m_Goodbye", game.goodbye);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 5. Her model.
            if (trip != null) SwapModel(scene, trip, data.game != null ? data.game.model : null, first, problems);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log(k_Log + "Scene: " + ScenePath);
        }

        // ------------------------------------------------------------------ model swap

        struct SavedReference
        {
            public UnityEngine.Object owner;
            public string propertyPath;
            public string targetPath;  // relative to the date's root
            public Type targetType;
        }

        static void SwapModel(Scene scene, DateBathroomTrip trip, string model, string first, List<string> problems)
        {
            if (string.IsNullOrEmpty(model)) return;
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_ModelFolder + "/Prefabs/" + model + ".prefab");
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(k_ModelFolder + "/Models/" + model + ".fbx").OfType<Avatar>().FirstOrDefault();
            if (modelPrefab == null || avatar == null)
            {
                problems.Add("Model \"" + model + "\" not found in " + k_ModelFolder + " (prefab or avatar missing).");
                return;
            }

            Animator dateAnimator = new SerializedObject(trip).FindProperty("m_Date").objectReferenceValue as Animator;
            if (dateAnimator == null)
            {
                problems.Add("Date Setup has no date Animator, so her model wasn't swapped.");
                return;
            }
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(dateAnimator.gameObject);
            if (root == null)
            {
                problems.Add("The date isn't a model prefab, so her model wasn't swapped.");
                return;
            }
            string oldModel = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(root));
            string oldModelName = Path.GetFileNameWithoutExtension(oldModel);

            // Remember everything in the scene that points into the date, to repair anything the swap breaks.
            List<SavedReference> saved = new List<SavedReference>();
            foreach (Component c in AllComponents<Component>(scene))
            {
                if (c == null) continue;
                SerializedProperty it = new SerializedObject(c).GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                    Transform target = TransformOf(it.objectReferenceValue);
                    if (target == null || !target.IsChildOf(root.transform)) continue;
                    if (it.propertyPath == "m_GameObject" || it.propertyPath.StartsWith("m_Children") || it.propertyPath == "m_Father") continue;
                    SavedReference r = new SavedReference();
                    r.owner = c;
                    r.propertyPath = it.propertyPath;
                    r.targetPath = PathFrom(root.transform, target);
                    r.targetType = it.objectReferenceValue.GetType();
                    saved.Add(r);
                }
            }

            PrefabReplacingSettings settings = new PrefabReplacingSettings();
            settings.objectMatchMode = ObjectMatchMode.ByName; // the models share bone names
            settings.prefabOverridesOptions = PrefabOverridesOptions.KeepAllPossibleOverrides;
            settings.changeRootNameToAssetName = false;
            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(root, modelPrefab, settings, InteractionMode.AutomatedAction);

            foreach (Animator a in root.GetComponentsInChildren<Animator>(true)) a.avatar = avatar;
            root.name = model + " - Seated_Date (" + first + ")";

            int repaired = 0, unresolved = 0;
            foreach (SavedReference r in saved)
            {
                if (r.owner == null) continue;
                SerializedObject so = new SerializedObject(r.owner);
                SerializedProperty p = so.FindProperty(r.propertyPath);
                if (p == null || p.objectReferenceValue != null) continue;
                UnityEngine.Object fixedTarget = Resolve(root.transform, r.targetPath, r.targetType, oldModelName, model);
                if (fixedTarget != null)
                {
                    p.objectReferenceValue = fixedTarget;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    repaired++;
                }
                else
                {
                    unresolved++;
                    problems.Add("After the model swap, " + r.owner.GetType().Name + "." + r.propertyPath + " lost its link to "
                        + r.targetPath + " (" + r.targetType.Name + ").");
                }
            }
            Debug.Log(k_Log + "Model: " + oldModelName + " -> " + model + ". " + saved.Count + " link(s) into the date checked, "
                + repaired + " repaired, " + unresolved + " lost.");
        }

        static UnityEngine.Object Resolve(Transform root, string path, Type type, string oldModel, string newModel)
        {
            Transform t = path.Length == 0 ? root : root.Find(path);
            if (t == null)
            {
                string leaf = path.Substring(path.LastIndexOf('/') + 1);
                string renamed = ReplaceIgnoreCase(leaf, oldModel, newModel);
                t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == leaf || x.name == renamed
                    || string.Equals(x.name, renamed, StringComparison.OrdinalIgnoreCase));
            }
            if (t == null) return null;
            if (type == typeof(GameObject)) return t.gameObject;
            return t.GetComponent(type);
        }

        // ------------------------------------------------------------------ verify

        static void Verify(List<string> problems)
        {
            JessicaCharacterData data = JessicaDataLoader.LoadFromResources();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ConversationScript conversation = AssetDatabase.LoadAssetAtPath<ConversationScript>(k_ConversationPath);
            PhoneContents phone = AssetDatabase.LoadAssetAtPath<PhoneContents>(k_PhonePath);

            Check(problems, conversation != null && conversation.nodes.Count == data.objectives.Count, "conversation has all objectives");
            Check(problems, conversation != null && conversation.nodes.All(n => n.choices.Count == 4), "every objective has 4 choices");
            Check(problems, Get<ConversationController>(scene, "m_Conversation") == conversation, "scene uses her conversation");
            Check(problems, Get<DatePhone>(scene, "m_Contents") == phone, "scene uses her phone");

            DateBathroomTrip trip = AllComponents<DateBathroomTrip>(scene).FirstOrDefault();
            if (trip != null)
            {
                SerializedProperty list = new SerializedObject(trip).FindProperty("m_PurseContents");
                Check(problems, list.arraySize == data.evidence.purse.items.Count, "purse has all " + data.evidence.purse.items.Count + " items");
                bool prefabsOk = true;
                for (int i = 0; i < list.arraySize; i++)
                {
                    SerializedProperty e = list.GetArrayElementAtIndex(i);
                    if (e.FindPropertyRelative("kind").intValue == (int)PurseItems.Kind.Prefab
                        && e.FindPropertyRelative("prefab").objectReferenceValue == null) prefabsOk = false;
                }
                Check(problems, prefabsOk, "every gun / tampon / licence has its prefab");

                Animator date = new SerializedObject(trip).FindProperty("m_Date").objectReferenceValue as Animator;
                GameObject root = date != null ? PrefabUtility.GetOutermostPrefabInstanceRoot(date.gameObject) : null;
                string source = root != null ? AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(root)) : "";
                string model = data.game != null ? data.game.model : "";
                Check(problems, source.EndsWith("/" + model + ".prefab"), "date is the " + model + " model (found " + source + ")");
                Check(problems, date != null && date.avatar != null && date.avatar.name.StartsWith(model), "date uses the " + model + " skeleton");
                Check(problems, date != null && date.runtimeAnimatorController != null, "date still has her seated animation");
            }
            else problems.Add("No Date Setup (DateBathroomTrip) in her scene.");

            DateEnding ending = AllComponents<DateEnding>(scene).FirstOrDefault();
            Check(problems, ending != null && new SerializedObject(ending).FindProperty("m_SheIsASpy").boolValue == data.isSpy,
                "CIA ending knows she is " + (data.isSpy ? "a spy" : "innocent"));

            List<string> leftovers = new List<string>();
            foreach (MonoBehaviour mb in AllComponents<MonoBehaviour>(scene))
            {
                if (!IsTeamDateScript(mb)) continue;
                SerializedProperty it = new SerializedObject(mb).GetIterator();
                while (it.Next(true))
                    if (it.propertyType == SerializedPropertyType.String && it.stringValue.Contains("Emily"))
                        leftovers.Add(mb.GetType().Name + "." + it.propertyPath);
            }
            Check(problems, leftovers.Count == 0, "no \"Emily\" left in the date text" + (leftovers.Count > 0 ? ": " + string.Join(", ", leftovers.ToArray()) : ""));

            // Same number of working links in the date systems as the team's scene has.
            int ours = CountLinks(scene);
            Scene baseScene = EditorSceneManager.OpenScene(k_BaseScene, OpenSceneMode.Additive);
            int theirs = CountLinks(baseScene);
            EditorSceneManager.CloseScene(baseScene, true);
            Check(problems, ours == theirs, "all " + theirs + " links in the date systems still work (found " + ours + ")");

            // Her own lines and newspaper text, not Emily's.
            JessicaGameData g = data.game ?? new JessicaGameData();
            Check(problems, StringOf<DateBathroomTrip>(scene, "m_PurseCaughtLine") == g.purseCaughtLine, "she has her own purse-caught line");
            Check(problems, StringOf<DateOrder>(scene, "m_PhoneCaughtLine") == g.phoneCaughtLine, "she has her own phone-caught line");
            Check(problems, StringOf<DateEnding>(scene, "m_Goodbye") == g.goodbye, "she has her own goodbye");
            Check(problems, g.ending == null || StringOf<DateEnding>(scene, "m_WinCaption") == g.ending.winCaption, "her newspaper caption is set");
            Check(problems, g.failure == null || StringOf<DateFailure>(scene, "m_Headline") == g.failure.headline, "her bad-date newspaper is set");
            DateOrder orderCheck = AllComponents<DateOrder>(scene).FirstOrDefault();
            SerializedProperty orderLines = orderCheck != null ? new SerializedObject(orderCheck).FindProperty("m_Lines") : null;
            Check(problems, orderLines != null && orderLines.arraySize == g.orderLines.Count
                && orderLines.GetArrayElementAtIndex(1).FindPropertyRelative("text").stringValue == g.orderLines[1].text, "she orders her own food");
            Check(problems, conversation != null && g.hitReactions.Count > 0 && conversation.hitReactions.SequenceEqual(g.hitReactions), "she has her own hit reactions");
            Check(problems, phone != null && phone.notifications.Count == data.evidence.phone.notifications.Count
                && phone.instagram.Count == data.evidence.phone.instagram.Count && phone.calendar.Count == data.evidence.phone.calendar.Count
                && phone.contacts.Count == data.evidence.phone.contacts.Count && phone.notes.Count == data.evidence.phone.notes.Count,
                "her phone has its notifications, Instagram, calendar, contacts and notes");
            int drawn = data.evidence.phone.photos.Count(ph => !string.IsNullOrWhiteSpace(ph.picture));
            Check(problems, phone != null && phone.photos.Count(ph => ph.image != null) == drawn, "all " + drawn + " of her drawn photos have their picture");

            // The title screen's SECOND DATE button starts her date.
            Check(problems, EditorBuildSettings.scenes.Any(s => s.path == ScenePath && s.enabled), "her scene is in the game's scene list");
            Scene titleScene = EditorSceneManager.OpenScene(k_TitleScene, OpenSceneMode.Additive);
            TechCeoDatingSim.TitleScreen.TitleScreenController titleMenu =
                AllComponents<TechCeoDatingSim.TitleScreen.TitleScreenController>(titleScene).FirstOrDefault();
            SerializedProperty titleDates = titleMenu != null ? new SerializedObject(titleMenu).FindProperty("m_Dates") : null;
            string buttonScene = titleDates != null && titleDates.arraySize > k_TitleButton
                ? titleDates.GetArrayElementAtIndex(k_TitleButton).FindPropertyRelative("scene").stringValue : "(none)";
            EditorSceneManager.CloseScene(titleScene, true);
            Check(problems, buttonScene == Path.GetFileNameWithoutExtension(ScenePath),
                "title screen SECOND DATE button starts her date (it starts \"" + buttonScene + "\")");

            // Her grandmother's note: can the purse font draw it?
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>(k_FontResource);
            JessicaPurseItem note = data.evidence.purse.items.FirstOrDefault(i => i.kind == "Note");
            if (font != null && note != null)
            {
                uint[] missing;
                bool ok = font.HasCharacters(note.text.Replace("\n", ""), out missing, true, true);
                string missingText = missing != null ? new string(missing.Select(u => (char)u).ToArray()) : "";
                Check(problems, ok, "purse font can draw her grandmother's note" + (ok ? "" : " (missing: " + missingText + ")"));
            }

            // The phone font only has plain English letters.
            List<string> nonAscii = new List<string>();
            JessicaEvidence evidence = new JessicaEvidence(data);
            foreach (JessicaPhoneThread t in evidence.PhoneThreads)
                foreach (JessicaPhoneMessage m in t.messages)
                    if (m.text.Any(ch => ch > 126)) nonAscii.Add(t.id);
            Check(problems, nonAscii.Count == 0, "phone text is plain English letters");

            // A prop actually builds.
            GameObject licencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_PropFolder + "/Jessica California concealed carry licence.prefab");
            if (licencePrefab != null)
            {
                GameObject test = (GameObject)UnityEngine.Object.Instantiate(licencePrefab);
                test.GetComponent<JessicaPurseProp>().Build();
                int texts = test.GetComponentsInChildren<TextMeshPro>(true).Length;
                bool hasCollider = test.GetComponent<BoxCollider>() != null;
                UnityEngine.Object.DestroyImmediate(test);
                Check(problems, texts > 5 && hasCollider, "carry licence prop builds (" + texts + " lines of text)");
            }
            else problems.Add("Carry licence prefab not found.");
        }

        static int CountLinks(Scene scene)
        {
            int n = 0;
            foreach (MonoBehaviour mb in AllComponents<MonoBehaviour>(scene))
            {
                if (!IsTeamDateScript(mb)) continue;
                SerializedProperty it = new SerializedObject(mb).GetIterator();
                while (it.Next(true))
                    if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null
                        && it.propertyPath != "m_Script" && !it.propertyPath.StartsWith("m_PurseContents")) n++;
            }
            return n;
        }

        static void Check(List<string> problems, bool ok, string what)
        {
            if (ok) Debug.Log(k_Log + "CHECK OK: " + what);
            else problems.Add("Check failed: " + what);
        }

        // ------------------------------------------------------------------ screenshots (optional)

        static void Screenshots(string folder)
        {
            Directory.CreateDirectory(folder);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            DateBathroomTrip trip = AllComponents<DateBathroomTrip>(scene).FirstOrDefault();
            Animator date = trip != null ? new SerializedObject(trip).FindProperty("m_Date").objectReferenceValue as Animator : null;
            if (date == null) return;

            GameObject camGo = null;
            try
            {
                // Pose her with her seated animation (undone again in finally).
                AnimationClip clip = date.runtimeAnimatorController != null ? date.runtimeAnimatorController.animationClips.FirstOrDefault() : null;
                if (clip != null)
                {
                    AnimationMode.StartAnimationMode();
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(date.gameObject, clip, clip.length * 0.25f);
                    AnimationMode.EndSampling();
                }

                Transform head = date.GetBoneTransform(HumanBodyBones.Head);
                Vector3 focus = head != null ? head.position : date.transform.position + Vector3.up;
                float ws = 4.255f;
                camGo = new GameObject("Jessica Screenshot Camera");
                camGo.hideFlags = HideFlags.HideAndDontSave; // never saved into the scene
                Camera cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 40f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 500f;

                Vector3 front = date.transform.forward;
                front.y = 0f;
                Shot(cam, focus + front.normalized * (1.1f * ws) + Vector3.up * (0.05f * ws), focus - Vector3.up * (0.25f * ws),
                    Path.Combine(folder, "jessica_front.png"));
                Shot(cam, focus + (front.normalized * 1.6f + date.transform.right * 1.2f).normalized * (2.2f * ws) + Vector3.up * (0.4f * ws),
                    focus - Vector3.up * (0.35f * ws), Path.Combine(folder, "jessica_table.png"));
            }
            catch (Exception e)
            {
                Debug.LogWarning(k_Log + "Screenshots failed (the build itself is fine): " + e.Message);
            }
            finally
            {
                if (camGo != null) UnityEngine.Object.DestroyImmediate(camGo);
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            }
        }

        static void Shot(Camera cam, Vector3 from, Vector3 lookAt, string file)
        {
            cam.transform.position = from;
            cam.transform.LookAt(lookAt);
            RenderTexture rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log(k_Log + "Screenshot: " + file);
        }

        // ------------------------------------------------------------------ helpers

        static bool IsTeamDateScript(MonoBehaviour mb)
        {
            return mb != null && mb.GetType().Namespace != null && mb.GetType().Namespace.StartsWith("TechCeoDatingSim.DateScene");
        }

        static IEnumerable<T> AllComponents<T>(Scene scene) where T : Component
        {
            foreach (GameObject go in scene.GetRootGameObjects())
                foreach (T c in go.GetComponentsInChildren<T>(true))
                    yield return c;
        }

        static T One<T>(Scene scene, List<string> problems) where T : Component
        {
            List<T> found = AllComponents<T>(scene).ToList();
            if (found.Count == 0) problems.Add("No " + typeof(T).Name + " found in the scene.");
            else if (found.Count > 1) problems.Add("More than one " + typeof(T).Name + " in the scene; only the first was set up.");
            return found.FirstOrDefault();
        }

        static void Set<T>(Scene scene, string field, UnityEngine.Object value, List<string> problems) where T : Component
        {
            T c = One<T>(scene, problems);
            if (c == null) return;
            SerializedObject so = new SerializedObject(c);
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
            {
                problems.Add(typeof(T).Name + " has no field " + field + " (did the team rename it?).");
                return;
            }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (value != null && new SerializedObject(c).FindProperty(field).objectReferenceValue != value)
                problems.Add(typeof(T).Name + "." + field + " did not keep its link to " + value.name + ".");
        }

        static UnityEngine.Object Get<T>(Scene scene, string field) where T : Component
        {
            T c = AllComponents<T>(scene).FirstOrDefault();
            if (c == null) return null;
            SerializedProperty p = new SerializedObject(c).FindProperty(field);
            return p != null ? p.objectReferenceValue : null;
        }

        static string StringOf<T>(Scene scene, string field) where T : Component
        {
            T c = AllComponents<T>(scene).FirstOrDefault();
            SerializedProperty p = c != null ? new SerializedObject(c).FindProperty(field) : null;
            return p != null ? p.stringValue : null;
        }

        static void SetString(SerializedObject so, string field, string value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p != null && !string.IsNullOrEmpty(value)) p.stringValue = value;
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Transform TransformOf(UnityEngine.Object o)
        {
            GameObject go = o as GameObject;
            if (go != null) return go.transform;
            Component c = o as Component;
            return c != null ? c.transform : null;
        }

        static string PathFrom(Transform root, Transform t)
        {
            if (t == root) return "";
            string path = t.name;
            for (Transform p = t.parent; p != null && p != root; p = p.parent) path = p.name + "/" + path;
            return path;
        }

        static float MassFor(string kind)
        {
            switch (kind)
            {
                case "Gun": return 0.6f;
                case "Gum": return 0.03f;
                case "Lipstick": return 0.03f;
                case "Tampon": return 0.005f;
                case "HairTie": return 0.003f;
                case "Note": return 0.002f;
                case "Money": return 0.004f;
                case "Photo": return 0.006f;
                default: return 0.005f; // cards
            }
        }

        static string FirstName(string full)
        {
            string[] parts = (full ?? "").Trim().Split(' ');
            return parts.Length > 0 ? parts[0] : full;
        }

        static string Lower(string s)
        {
            return string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        static string SafeFileName(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
            return s;
        }

        static string ReplaceIgnoreCase(string s, string find, string with)
        {
            if (string.IsNullOrEmpty(find)) return s;
            int i = s.IndexOf(find, StringComparison.OrdinalIgnoreCase);
            return i < 0 ? s : s.Substring(0, i) + with + s.Substring(i + find.Length);
        }

        static string CommandLineValue(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == flag) return args[i + 1];
            return null;
        }
    }
}
