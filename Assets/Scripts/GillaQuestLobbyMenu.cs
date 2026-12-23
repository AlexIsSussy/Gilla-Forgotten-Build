using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;
using Gilla.Rendering;

/// <summary>
/// Quest quick menu: left Meta menu button toggles it; enter a five-character
/// room code and view the players currently spawned in the Photon Fusion room.
/// </summary>
public sealed class GillaQuestLobbyMenu : MonoBehaviour
{
    private Canvas canvas;
    private GraphicRaycaster graphicRaycaster;
    private InputField codeInput;
    private Text statusText;
    private Text playersText;
    private Text roomText;
    private Camera viewCamera;
    private bool visible;
    private bool menuWasDown;
    private bool triggerWasDown;
    private float nextRefresh;
    private LineRenderer pointerLine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (GameObject.Find("Gilla_QuestLobbyMenu_Runtime") != null) return;
        var host = new GameObject("Gilla_QuestLobbyMenu_Runtime");
        DontDestroyOnLoad(host);
        host.AddComponent<GillaQuestLobbyMenu>();
    }

    private void Update()
    {
        if (viewCamera == null) viewCamera = Camera.main;
        if (canvas == null && viewCamera != null) BuildUI();

        InputDevice left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        bool menuDown = false;
        if (left.isValid) left.TryGetFeatureValue(CommonUsages.menuButton, out menuDown);
        if (menuDown && !menuWasDown) SetVisible(!visible);
        menuWasDown = menuDown;

        UpdatePointer();
        if (!visible || canvas == null) return;

        if (viewCamera != null)
        {
            canvas.transform.position = viewCamera.transform.position + viewCamera.transform.forward * 1.05f;
            canvas.transform.rotation = viewCamera.transform.rotation;
        }

        HandleControllerClick();
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            RefreshRoomInfo();
        }
    }

    private void BuildUI()
    {
        var canvasObject = new GameObject("Gilla Lobby Menu Canvas");
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = viewCamera;
        canvas.sortingOrder = 500;
        var rect = canvas.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(900f, 900f);
        canvasObject.transform.localScale = Vector3.one * 0.0011f;
        graphicRaycaster = canvasObject.AddComponent<GraphicRaycaster>();
        canvasObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
        var collider = canvasObject.AddComponent<BoxCollider>();
        collider.size = new Vector3(900f, 900f, 2f);
        collider.center = Vector3.zero;

        EnsureEventSystem();

        var panel = MakeUIObject("Panel", canvasObject.transform, new Vector2(900, 900), Vector2.zero);
        panel.GetComponent<Image>().color = new Color(0.008f, 0.012f, 0.014f, 1f);

        MakeText("GILLA LOBBY", panel.transform, new Vector2(820, 72), new Vector2(0, 250),
            42, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        MakeText("ENTER A ROOM CODE OR CHECK WHO IS HERE", panel.transform, new Vector2(820, 42), new Vector2(0, 195),
            22, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.65f, 0.75f, 0.75f));

        var inputObject = MakeUIObject("Room Code Input", panel.transform, new Vector2(520, 76), new Vector2(-90, 285));
        var inputImage = inputObject.GetComponent<Image>();
        inputImage.color = new Color(0.12f, 0.15f, 0.16f, 1f);
        codeInput = inputObject.AddComponent<InputField>();
        codeInput.characterLimit = NetworkBootstrap.PublicCodeLength;
        codeInput.contentType = InputField.ContentType.Alphanumeric;
        codeInput.lineType = InputField.LineType.SingleLine;
        codeInput.targetGraphic = inputImage;
        var inputText = MakeText("Input Text", inputObject.transform, new Vector2(480, 66), Vector2.zero,
            34, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        codeInput.textComponent = inputText;
        var placeholder = MakeText("Placeholder", inputObject.transform, new Vector2(480, 66), Vector2.zero,
            28, FontStyle.Italic, TextAnchor.MiddleCenter, new Color(0.5f, 0.58f, 0.6f));
        placeholder.text = "5-CHARACTER CODE";
        codeInput.placeholder = placeholder;

        MakeButton("JOIN ROOM", panel.transform, new Vector2(220, 76), new Vector2(290, 285), JoinTypedCode);
        statusText = MakeText("Status", panel.transform, new Vector2(800, 48), new Vector2(0, 225),
            22, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);

        roomText = MakeText("Room Info", panel.transform, new Vector2(800, 42), new Vector2(0, 165),
            24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.75f, 0.85f, 0.8f));
        MakeText("PLAYERS IN THIS LOBBY", panel.transform, new Vector2(800, 42), new Vector2(0, 105),
            25, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        playersText = MakeText("Player List", panel.transform, new Vector2(780, 155), new Vector2(0, -325),
            23, FontStyle.Normal, TextAnchor.UpperCenter, new Color(0.82f, 0.86f, 0.86f));
        playersText.horizontalOverflow = HorizontalWrapMode.Wrap;
        playersText.verticalOverflow = VerticalWrapMode.Overflow;

        string[] keyRows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        float[] keyY = { 35f, -35f, -105f, -175f };
        for (int row = 0; row < keyRows.Length; row++)
        {
            string keys = keyRows[row];
            float keyWidth = row == 3 ? 66f : 62f;
            float total = keys.Length * (keyWidth + 5f) - 5f;
            float startX = -total * 0.5f + keyWidth * 0.5f;
            for (int k = 0; k < keys.Length; k++)
            {
                char key = keys[k];
                MakeButton(key.ToString(), panel.transform, new Vector2(keyWidth, 58f),
                    new Vector2(startX + k * (keyWidth + 5f), keyY[row]), () => AppendCodeCharacter(key));
            }
        }
        MakeButton("BACKSPACE", panel.transform, new Vector2(190, 54), new Vector2(-180, -245), DeleteCodeCharacter);
        MakeButton("CLEAR", panel.transform, new Vector2(150, 54), new Vector2(0, -245), () => codeInput.text = "");

        MakeButton("CLOSE", panel.transform, new Vector2(170, 58), new Vector2(0, -420), () => SetVisible(false));
        SetVisible(false);
        RefreshRoomInfo();
    }

    private static GameObject MakeUIObject(string name, Transform parent, Vector2 size, Vector2 position)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return go;
    }

    private static Text MakeText(string name, Transform parent, Vector2 size, Vector2 position,
        int fontSize, FontStyle style, TextAnchor alignment, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static void MakeButton(string label, Transform parent, Vector2 size, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        var go = MakeUIObject(label + " Button", parent, size, position);
        go.GetComponent<Image>().color = new Color(0.12f, 0.34f, 0.29f, 1f);
        var button = go.AddComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        button.onClick.AddListener(action);
        var text = MakeText("Label", go.transform, size, Vector2.zero, 25, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        text.text = label;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var events = new GameObject("Gilla Lobby Menu EventSystem");
        events.AddComponent<EventSystem>();
        events.AddComponent<StandaloneInputModule>();
        DontDestroyOnLoad(events);
    }

    private void SetVisible(bool value)
    {
        visible = value;
        GillaPSXRetroRendererFeature.UIOverrideActive = value;
        if (canvas != null) canvas.gameObject.SetActive(value);
        if (value && codeInput != null)
        {
            codeInput.text = "";
            if (statusText != null) statusText.text = "TYPE A ROOM CODE, THEN SELECT JOIN ROOM";
        }
    }

    private void JoinTypedCode()
    {
        string code = codeInput == null ? "" : codeInput.text.Trim().ToUpperInvariant();
        if (code.Length != NetworkBootstrap.PublicCodeLength)
        {
            statusText.text = "ROOM CODES MUST BE 5 CHARACTERS";
            return;
        }
        var network = NetworkBootstrap.Instance;
        if (network == null)
        {
            statusText.text = "NETWORK IS NOT READY";
            return;
        }
        statusText.text = "JOINING " + code + "...";
        network.JoinRoom(code);
    }

    private void RefreshRoomInfo()
    {
        var network = NetworkBootstrap.Instance;
        if (network == null)
        {
            if (roomText != null) roomText.text = "NETWORK: STARTING";
            if (playersText != null) playersText.text = "Waiting for network...";
            return;
        }

        if (roomText != null)
            roomText.text = "ROOM: " + network.RoomLabel + "     PLAYERS: " + network.PlayerCount;

        if (playersText == null) return;
        var names = new List<string>();
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe ape = NetworkApe.All[i];
            if (ape == null) continue;
            string playerName = ape.PlayerName;
            if (string.IsNullOrEmpty(playerName)) playerName = "PLAYER " + ape.PlayerId;
            names.Add("• " + playerName);
        }
        playersText.text = names.Count == 0 ? "No player avatars detected yet." : string.Join("\n", names.ToArray());
        if (statusText != null && !network.Joining && network.Runner != null && network.Runner.IsRunning)
            statusText.text = "CONNECTED";
    }

    private void AppendCodeCharacter(char character)
    {
        if (codeInput == null || codeInput.text.Length >= codeInput.characterLimit) return;
        codeInput.text += char.ToUpperInvariant(character);
        codeInput.caretPosition = codeInput.text.Length;
    }

    private void DeleteCodeCharacter()
    {
        if (codeInput == null || codeInput.text.Length == 0) return;
        codeInput.text = codeInput.text.Substring(0, codeInput.text.Length - 1);
    }

    private void UpdatePointer()
    {
        // The laser exists only while the room-code typer is open.
        if (!visible || canvas == null || !canvas.gameObject.activeInHierarchy)
        {
            if (pointerLine != null) pointerLine.enabled = false;
            return;
        }
        if (viewCamera == null) return;
        InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (!right.isValid)
        {
            if (pointerLine != null) pointerLine.enabled = false;
            return;
        }
        Vector3 start;
        Quaternion controllerRotation;
        if (!GetRightControllerPose(right, out start, out controllerRotation)) return;
        Vector3 direction = controllerRotation * Vector3.forward;
        if (pointerLine == null)
        {
            var pointerObject = new GameObject("Gilla Lobby Controller Pointer");
            pointerLine = pointerObject.AddComponent<LineRenderer>();
            pointerLine.positionCount = 2;
            pointerLine.startWidth = 0.012f;
            pointerLine.endWidth = 0.006f;
            pointerLine.material = new Material(Shader.Find("Sprites/Default"));
            pointerLine.startColor = new Color(0.3f, 1f, 0.75f, 0.95f);
            pointerLine.endColor = new Color(0.3f, 1f, 0.75f, 0.25f);
            pointerLine.useWorldSpace = true;
        }
        pointerLine.enabled = true;
        {
            pointerLine.SetPosition(0, start);
            Vector3 pointerEnd = start + direction * 4f;
            Plane menuPlane = new Plane(canvas.transform.forward, canvas.transform.position);
            float menuDistance;
            if (menuPlane.Raycast(new Ray(start, direction), out menuDistance) && menuDistance >= 0f && menuDistance <= 4f)
                pointerEnd = start + direction * Mathf.Max(0f, menuDistance - 0.025f);
            pointerLine.SetPosition(1, pointerEnd);
        }
    }

    private bool GetRightControllerPose(InputDevice device, out Vector3 worldPosition, out Quaternion worldRotation)
    {
        worldPosition = Vector3.zero;
        worldRotation = Quaternion.identity;
        Vector3 trackingPosition;
        Quaternion trackingRotation;
        if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out trackingPosition) ||
            !device.TryGetFeatureValue(CommonUsages.deviceRotation, out trackingRotation))
            return false;

        // XR device poses are relative to the tracking origin, not the HMD camera.
        Transform trackingOrigin = viewCamera != null && viewCamera.transform.parent != null
            ? viewCamera.transform.parent
            : transform;
        worldPosition = trackingOrigin.TransformPoint(trackingPosition);
        worldRotation = trackingOrigin.rotation * trackingRotation;
        return true;
    }

    private void HandleControllerClick()
    {
        InputDevice right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (!right.isValid) return;

        bool trigger = false;
        if (!right.TryGetFeatureValue(CommonUsages.triggerButton, out trigger)) return;

        if (trigger && !triggerWasDown && canvas != null && graphicRaycaster != null &&
            EventSystem.current != null && viewCamera != null)
        {
            Vector3 origin;
            Quaternion rotation;
            if (GetRightControllerPose(right, out origin, out rotation))
            {
                // Intersect the controller ray with the menu's world-space plane.
                // This avoids depending on a physics collider being hit first.
                Ray ray = new Ray(origin, rotation * Vector3.forward);
                Plane menuPlane = new Plane(canvas.transform.forward, canvas.transform.position);
                float distance;
                if (menuPlane.Raycast(ray, out distance) && distance >= 0f && distance <= 5f)
                {
                    Vector3 worldHit = ray.GetPoint(distance);
                    Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(viewCamera, worldHit);
                    var pointer = new PointerEventData(EventSystem.current)
                    {
                        position = screenPoint,
                        button = PointerEventData.InputButton.Left,
                        clickCount = 1
                    };

                    var results = new List<RaycastResult>();
                    graphicRaycaster.Raycast(pointer, results);
                    if (results.Count > 0)
                    {
                        GameObject target = results[0].gameObject;
                        pointer.pointerCurrentRaycast = results[0];
                        pointer.pointerPressRaycast = results[0];
                        GameObject pressed = ExecuteEvents.ExecuteHierarchy(
                            target, pointer, ExecuteEvents.pointerDownHandler);
                        if (pressed == null) pressed = target;
                        pointer.pointerPress = pressed;
                        pointer.rawPointerPress = target;
                        pointer.eligibleForClick = true;
                        ExecuteEvents.Execute(pressed, pointer, ExecuteEvents.pointerUpHandler);
                        ExecuteEvents.Execute(pressed, pointer, ExecuteEvents.pointerClickHandler);
                        pointer.eligibleForClick = false;
                        pointer.pointerPress = null;
                    }
                }
            }
        }
        triggerWasDown = trigger;
    }}
