using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace TechCeoDatingSim.TitleScreen.EditorTools
{
    /// <summary>
    /// Takes a screenshot of the title screen as it looks when you play it, with the redacted
    /// word ("spy") showing. Menu: Tech CEO Dating Sim > Title screen screenshot (word showing).
    /// It opens the title scene, plays it until the menu has faded in, holds the word on screen,
    /// saves <see cref="k_Output"/> (without your controllers or their pointer lines in it), stops
    /// playing and goes back to the scene you had open.
    /// </summary>
    [InitializeOnLoad]
    static class TitleScreenshot
    {
        const string k_Scene = "Assets/Scenes/Title/TitleScene.unity";
        const string k_Output = "Screenshots/TitleScreen_Spy.png";
        // if this file exists when scripts load, a screenshot is taken once (and the file deleted)
        const string k_Request = "Temp/TakeTitleScreenshot";
        const string k_PendingKey = "TechCeoDatingSim.TitleScreenshot.pending";
        const string k_AskedAtKey = "TechCeoDatingSim.TitleScreenshot.askedAt";
        const string k_ReturnKey = "TechCeoDatingSim.TitleScreenshot.return";
        // how long it plays before the shot: the fade from black and the menu's fade-in are done by then
        const float k_SettleSeconds = 4f;
        const int k_Width = 1920;
        const int k_Height = 1080;

        static double s_PlayStarted = -1;
        static int s_RevealFrame = -1;

        static TitleScreenshot()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.delayCall += CheckRequest;
        }

        [MenuItem("Tech CEO Dating Sim/Title screen screenshot (word showing)")]
        static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Title screenshot] Stop playing first, then try again.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var current = SceneManager.GetActiveScene().path;
            if (current != k_Scene)
            {
                SessionState.SetString(k_ReturnKey, current);
                EditorSceneManager.OpenScene(k_Scene, OpenSceneMode.Single);
            }
            else
                SessionState.EraseString(k_ReturnKey);
            SessionState.SetBool(k_PendingKey, true);
            SessionState.SetFloat(k_AskedAtKey, (float)EditorApplication.timeSinceStartup);
            s_PlayStarted = -1;
            s_RevealFrame = -1;
            EditorApplication.isPlaying = true;
        }

        static void CheckRequest()
        {
            if (!File.Exists(k_Request))
                return;
            File.Delete(k_Request);
            Begin();
        }

        static bool Pending => SessionState.GetBool(k_PendingKey, false);

        static void Update()
        {
            if (!Pending)
                return;
            if (!EditorApplication.isPlaying)
            {
                // never got going (e.g. compile errors): don't take one the next time you press Play
                if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                    EditorApplication.timeSinceStartup - SessionState.GetFloat(k_AskedAtKey, 0f) > 30.0)
                    Finish();
                return;
            }
            if (s_PlayStarted < 0)
            {
                s_PlayStarted = EditorApplication.timeSinceStartup;
                return;
            }
            if (EditorApplication.timeSinceStartup - s_PlayStarted < k_SettleSeconds)
                return;
            if (s_RevealFrame < 0)
            {
                Reveal();
                s_RevealFrame = Time.frameCount;
                return;
            }
            // give the text a couple of frames to redraw
            if (Time.frameCount < s_RevealFrame + 2)
                return;
            Capture();
            Finish();
            EditorApplication.isPlaying = false;
        }

        // Stops the word flickering and leaves it showing.
        static void Reveal()
        {
            var flicker = Object.FindAnyObjectByType<RedactedWordFlicker>();
            if (flicker == null)
            {
                Debug.LogWarning("[Title screenshot] Couldn't find the redacted word on the title screen.");
                return;
            }
            flicker.StopAllCoroutines();
            var shown = typeof(RedactedWordFlicker)
                .GetField("m_Shown", BindingFlags.NonPublic | BindingFlags.Instance)?
                .GetValue(flicker) as string;
            var text = flicker.GetComponent<TMP_Text>();
            if (text == null || string.IsNullOrEmpty(shown))
            {
                Debug.LogWarning("[Title screenshot] Couldn't show the redacted word.");
                return;
            }
            text.text = shown;
            text.ForceMeshUpdate();
        }

        // What the player sees, rendered at 1920x1080.
        static void Capture()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    if (c.isActiveAndEnabled && c.targetTexture == null && (cam == null || c.depth > cam.depth))
                        cam = c;
            }
            if (cam == null)
            {
                Debug.LogError("[Title screenshot] No camera to take it with.");
                return;
            }

            var hidden = HideControllers();
            var rt = new RenderTexture(k_Width, k_Height, 24, RenderTextureFormat.ARGB32);
            var eye = cam.stereoTargetEye;
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request))
                RenderPipeline.SubmitRenderRequest(cam, request);
            else
            {
                var target = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = target;
            }
            cam.stereoTargetEye = eye;
            foreach (var r in hidden)
                if (r != null)
                    r.enabled = true;

            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(k_Width, k_Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, k_Width, k_Height), 0, 0);
            tex.Apply();
            RenderTexture.active = active;

            Directory.CreateDirectory(Path.GetDirectoryName(k_Output));
            File.WriteAllBytes(k_Output, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
            Debug.Log($"[Title screenshot] Saved {Path.GetFullPath(k_Output)}");
        }

        // Switches off what draws your controllers or hands, their pointer lines and the dots at the
        // ends of them, just for the shot. Returns what it switched off, to switch back on.
        static List<Renderer> HideControllers()
        {
            var hide = new HashSet<Renderer>();
            // the rig: controllers, hands and the rays on them
            foreach (var origin in Object.FindObjectsByType<XROrigin>(FindObjectsSortMode.None))
                hide.UnionWith(origin.GetComponentsInChildren<Renderer>());
            // pointer lines anywhere
            hide.UnionWith(Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None));
            // the dots at the ends of the rays (made at the top of the scene, not on the controllers)
            foreach (var line in Object.FindObjectsByType<XRInteractorLineVisual>(FindObjectsSortMode.None))
            {
                AddRenderers(hide, line.reticle);
                AddRenderers(hide, line.blockedReticle);
            }
            var reticleField = typeof(XRInteractorReticleVisual).GetField("m_ReticleInstance", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (var visual in Object.FindObjectsByType<XRInteractorReticleVisual>(FindObjectsSortMode.None))
                AddRenderers(hide, reticleField?.GetValue(visual) as GameObject);
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.name.IndexOf("reticle", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    hide.Add(r);

            var hidden = new List<Renderer>();
            foreach (var r in hide)
            {
                if (r == null || !r.enabled)
                    continue;
                r.enabled = false;
                hidden.Add(r);
            }
            return hidden;
        }

        static void AddRenderers(HashSet<Renderer> into, GameObject go)
        {
            if (go != null)
                into.UnionWith(go.GetComponentsInChildren<Renderer>());
        }

        static void Finish()
        {
            SessionState.SetBool(k_PendingKey, false);
            s_PlayStarted = -1;
            s_RevealFrame = -1;
        }

        // back in the editor: reopen the scene you had open before
        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode)
                return;
            Finish();
            var back = SessionState.GetString(k_ReturnKey, "");
            SessionState.EraseString(k_ReturnKey);
            if (!string.IsNullOrEmpty(back) && File.Exists(back))
                EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
        }
    }
}
