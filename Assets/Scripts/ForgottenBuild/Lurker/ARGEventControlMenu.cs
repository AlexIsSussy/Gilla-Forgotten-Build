using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.SceneManagement;

/// <summary>
/// Local ARG event control panel. Left-controller X opens/closes it.
/// Left stick selects rows; right-controller A activates the selected row.
/// </summary>
public sealed class ARGEventControlMenu : MonoBehaviour
{
    // The manual ARG control panel is intentionally disabled in this build.
    // The paranormal sequence scripts remain available, but no controller menu is spawned.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallMenuIndependently()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Debug.Log("[Gilla ARG] Manual event control menu disabled.");
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureInstalled(scene);
    }

    private static void EnsureInstalled(Scene scene)
    {
        if (!scene.IsValid()) return;
        ARGEventControlMenu[] existing = FindObjectsByType<ARGEventControlMenu>(FindObjectsSortMode.None);
        for (int i = 0; i < existing.Length; i++)
            if (existing[i] != null) return;

        GameObject host = new GameObject("ForgottenBuild_ARG_EventMenu_Controller");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<ARGEventControlMenu>();
        Debug.Log("[Gilla ARG] Controller event menu installed independently of the Lurker spawner.");
    }

    private void Awake()
    {
        Debug.Log("[Gilla ARG] Event menu controller is active. Press X on the LEFT controller to open it.");
    }
    private const float StickDeadZone = 0.65f;
    private readonly string[] rows =
    {
        "START FULL EVENT",
        "DELAY - 5 SECONDS",
        "DELAY + 5 SECONDS",
        "CANCEL SCHEDULED EVENT",
        "CLOSE MENU"
    };

    private int selectedRow;
    private float delaySeconds;
    private bool visible;
    private bool previousX;
    private bool previousA;
    private bool stickReady = true;
    private Coroutine scheduledEvent;
    private Camera playerCamera;
    private Canvas canvas;
    private Text panelText;
    private string status = "Ready";
    private float nextCameraSearch;

    private void Update()
    {
        InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

        bool xPressed = false;
        bool aPressed = false;
        if (left.isValid)
            left.TryGetFeatureValue(CommonUsages.primaryButton, out xPressed); // Quest left-controller X
        if (right.isValid)
            right.TryGetFeatureValue(CommonUsages.primaryButton, out aPressed); // Quest right-controller A

        if (xPressed && !previousX)
        {
            visible = !visible;
            if (visible) EnsurePanel();
            UpdatePanel();
        }
        previousX = xPressed;

        if (!visible) return;
        EnsurePanel();

        Vector2 stick = Vector2.zero;
        if (left.isValid) left.TryGetFeatureValue(CommonUsages.primary2DAxis, out stick);
        if (stickReady && stick.y > StickDeadZone)
        {
            selectedRow = (selectedRow + rows.Length - 1) % rows.Length;
            stickReady = false;
            UpdatePanel();
        }
        else if (stickReady && stick.y < -StickDeadZone)
        {
            selectedRow = (selectedRow + 1) % rows.Length;
            stickReady = false;
            UpdatePanel();
        }
        else if (Mathf.Abs(stick.y) < 0.25f)
        {
            stickReady = true;
        }

        if (aPressed && !previousA) ActivateSelectedRow();
        previousA = aPressed;
    }

    private void EnsurePanel()
    {
        if (playerCamera == null && Time.unscaledTime >= nextCameraSearch)
        {
            nextCameraSearch = Time.unscaledTime + 1f;
            NetworkBootstrap rig = NetworkBootstrap.Instance;
            if (rig != null && rig.head != null)
                playerCamera = rig.head.GetComponentInChildren<Camera>(true);
            if (playerCamera == null) playerCamera = Camera.main;
            if (playerCamera == null)
            {
                Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
                for (int i = 0; i < cameras.Length; i++)
                    if (cameras[i] != null && cameras[i].isActiveAndEnabled)
                    {
                        playerCamera = cameras[i];
                        break;
                    }
            }
        }

        if (playerCamera == null) return;
        if (canvas != null)
        {
            if (canvas.transform.parent != playerCamera.transform)
                canvas.transform.SetParent(playerCamera.transform, false);
            return;
        }

        GameObject canvasObject = new GameObject("ForgottenBuild_ARG_EventMenu");
        canvasObject.transform.SetParent(playerCamera.transform, false);
        canvasObject.transform.localPosition = new Vector3(0f, -0.02f, 1.25f);
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = Vector3.one * 0.0015f;

        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = playerCamera;
        canvasObject.AddComponent<CanvasScaler>();
        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform rect = canvas.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(720f, 540f);

        GameObject background = new GameObject("Panel");
        background.transform.SetParent(canvasObject.transform, false);
        Image image = background.AddComponent<Image>();
        image.color = new Color(0.015f, 0.02f, 0.03f, 0.94f);
        RectTransform bgRect = background.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        GameObject textObject = new GameObject("MenuText");
        textObject.transform.SetParent(background.transform, false);
        panelText = textObject.AddComponent<Text>();
        panelText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (panelText.font == null)
            panelText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        panelText.fontSize = 31;
        if (panelText.font == null)
            Debug.LogError("[Gilla ARG] Event menu could not load Unity's built-in UI font.");
        panelText.alignment = TextAnchor.MiddleLeft;
        panelText.horizontalOverflow = HorizontalWrapMode.Wrap;
        panelText.verticalOverflow = VerticalWrapMode.Overflow;
        panelText.color = Color.white;
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(34f, 24f);
        textRect.offsetMax = new Vector2(-34f, -24f);

        UpdatePanel();
    }

    private void UpdatePanel()
    {
        if (canvas != null) canvas.gameObject.SetActive(visible);
        if (panelText == null) return;

        string content = "GILLA ARG EVENT CONTROL\n";
        content += "X: close/open     LEFT STICK: select     A: confirm\n\n";
        content += "EVENT DELAY: " + delaySeconds.ToString("0") + " seconds\n\n";
        for (int i = 0; i < rows.Length; i++)
            content += (i == selectedRow ? ">  " : "   ") + rows[i] + "\n";
        content += "\nSTATUS: " + status;
        panelText.text = content;
        if (canvas != null) canvas.gameObject.SetActive(visible);
    }

    private void ActivateSelectedRow()
    {
        switch (selectedRow)
        {
            case 0:
                if (scheduledEvent != null) StopCoroutine(scheduledEvent);
                scheduledEvent = StartCoroutine(RunEventAfterDelay());
                status = delaySeconds <= 0f
                    ? "Starting event..."
                    : "Event scheduled in " + delaySeconds.ToString("0") + " seconds.";
                break;
            case 1:
                delaySeconds = Mathf.Max(0f, delaySeconds - 5f);
                status = "Delay set to " + delaySeconds.ToString("0") + " seconds.";
                break;
            case 2:
                delaySeconds = Mathf.Min(600f, delaySeconds + 5f);
                status = "Delay set to " + delaySeconds.ToString("0") + " seconds.";
                break;
            case 3:
                if (scheduledEvent != null)
                {
                    StopCoroutine(scheduledEvent);
                    scheduledEvent = null;
                }
                status = "Scheduled event cancelled.";
                break;
            case 4:
                visible = false;
                break;
        }
        UpdatePanel();
    }

    private IEnumerator RunEventAfterDelay()
    {
        float remaining = delaySeconds;
        while (remaining > 0f)
        {
            status = "EVENT STARTS IN " + Mathf.CeilToInt(remaining) + "s";
            UpdatePanel();
            yield return new WaitForSecondsRealtime(1f);
            remaining -= 1f;
        }

        LurkerEyeSequence[] sequences =
            FindObjectsByType<LurkerEyeSequence>(FindObjectsSortMode.None);
        bool started = false;
        for (int i = 0; i < sequences.Length; i++)
        {
            if (sequences[i] == null || !sequences[i].isActiveAndEnabled) continue;
            if (sequences[i].ActivateFromMenu())
            {
                started = true;
                break;
            }
        }

        status = started
            ? "FULL EVENT ACTIVATED: monsters hidden, blackout, Eye spawned."
            : "Could not start: local player camera or event instance not found.";
        scheduledEvent = null;
        UpdatePanel();
    }
}
