using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>Tracks maze tags, marks every lobby arrival as tagged, and opens the alpha-completion room.</summary>
public sealed class GillaMazeTagProgress : MonoBehaviour
{
    private const int TagsRequired = 15;
    private const float TouchDistance = 0.38f;
    private const float RetagCooldown = 1.5f;
    private const string SaveKey = "Gilla.Maze.Tags";

    private readonly Dictionary<NetworkApe, float> nextTagTime = new Dictionary<NetworkApe, float>();
    private readonly HashSet<NetworkApe> styledPlayers = new HashSet<NetworkApe>();
    private Transform playerRoot;
    private Collider exitBarrier;
    private Renderer exitVisual;
    private TextMesh counterText;
    private Transform counterAnchor;
    private Vector3 completionRoomCenter;
    private Vector3 exitApproach;
    private int tags;
    private bool unlocked;
    private bool enteredCompletionRoom;

    public void Initialize(Transform localPlayer, Collider barrier, Renderer visual, Vector3 roomCenter)
    {
        playerRoot = localPlayer;
        exitBarrier = barrier;
        exitVisual = visual;
        completionRoomCenter = roomCenter;
        exitApproach = roomCenter + Vector3.left * 7f;
        tags = Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 0), 0, TagsRequired);
        unlocked = tags >= TagsRequired;
        BuildCompletionRoom();
        UpdateExit();
        CreateCounter();
        RefreshCounter();
        ApplyTaggedLookToEveryone();
    }

    private void Update()
    {
        if (playerRoot == null) return;
        ApplyTaggedLookToEveryone();
        if (!unlocked) CheckForTags();
        if (unlocked && !enteredCompletionRoom &&
            Vector3.Distance(playerRoot.position, exitApproach) < 2.4f)
        {
            enteredCompletionRoom = true;
            GillaTeleport.To(completionRoomCenter + Vector3.up * 1.45f, Vector3.forward);
            playerRoot.position = completionRoomCenter + Vector3.up * 1.45f;
        }
        EnsureCounterAnchor();
        RefreshCounter();
    }

    // Every player already in the lobby, including the first player in an empty
    // lobby, is marked. The scan also catches players as soon as they join later.
    private void ApplyTaggedLookToEveryone()
    {
        for (int i = NetworkApe.All.Count - 1; i >= 0; i--)
        {
            NetworkApe ape = NetworkApe.All[i];
            if (ape == null || ape.ape == null || styledPlayers.Contains(ape)) continue;
            Renderer[] renderers = ape.ape.GetComponentsInChildren<Renderer>(true);
            int part = 0;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;
                foreach (Material material in renderer.materials)
                {
                    Color taggedColor = (part++ % 2 == 0) ? Color.white : new Color(0.9f, 0.025f, 0.035f);
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", taggedColor);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", taggedColor);
                }
            }
            styledPlayers.Add(ape);
        }
    }

    private void CheckForTags()
    {
        NetworkApe localApe = null;
        for (int i = NetworkApe.All.Count - 1; i >= 0; i--)
        {
            NetworkApe candidate = NetworkApe.All[i];
            if (candidate == null || candidate.Object == null || !candidate.Object.IsValid) continue;
            if (candidate.Object.HasInputAuthority) { localApe = candidate; break; }
        }
        if (localApe == null) return;

        Transform[] localHands = { localApe.leftHand, localApe.rightHand };
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe other = NetworkApe.All[i];
            if (other == null || other == localApe || other.Object == null || !other.Object.IsValid) continue;
            float allowedAt;
            if (nextTagTime.TryGetValue(other, out allowedAt) && Time.time < allowedAt) continue;

            bool touched = false;
            Transform[] targets = { other.head, other.leftHand, other.rightHand };
            for (int h = 0; h < localHands.Length && !touched; h++)
            for (int t = 0; t < targets.Length; t++)
            {
                if (localHands[h] == null || targets[t] == null) continue;
                if ((localHands[h].position - targets[t].position).sqrMagnitude <= TouchDistance * TouchDistance)
                { touched = true; break; }
            }
            if (touched)
            {
                nextTagTime[other] = Time.time + RetagCooldown;
                AddTag();
                if (unlocked) return;
            }
        }
    }

    private void AddTag()
    {
        if (tags >= TagsRequired) return;
        tags++;
        PlayerPrefs.SetInt(SaveKey, tags);
        PlayerPrefs.Save();
        if (tags >= TagsRequired)
        {
            unlocked = true;
            UpdateExit();
            Debug.Log("[Gilla Maze] 15 tags reached. Alpha completion room unlocked.");
        }
        RefreshCounter();
    }

    private void UpdateExit()
    {
        if (exitBarrier != null) exitBarrier.enabled = !unlocked;
        if (exitVisual != null) exitVisual.enabled = !unlocked;
    }

    private void BuildCompletionRoom()
    {
        var room = new GameObject("Gilla_Alpha_Completion_Room");
        room.transform.position = completionRoomCenter;
        Material wall = new Material(Shader.Find("Standard"));
        wall.color = new Color(0.075f, 0.075f, 0.08f);
        Material floor = new Material(Shader.Find("Standard"));
        floor.color = new Color(0.16f, 0.16f, 0.17f);
        CreateRoomBlock(room.transform, "Completion Floor", completionRoomCenter + Vector3.down * 0.18f, new Vector3(12f, 0.36f, 10f), floor);
        CreateRoomBlock(room.transform, "Completion Ceiling", completionRoomCenter + Vector3.up * 3.5f, new Vector3(12f, 0.25f, 10f), wall);
        CreateRoomBlock(room.transform, "Completion Back Wall", completionRoomCenter + Vector3.forward * 5f + Vector3.up * 1.65f, new Vector3(12f, 3.3f, 0.25f), wall);
        CreateRoomBlock(room.transform, "Completion Left Wall", completionRoomCenter + Vector3.left * 6f + Vector3.up * 1.65f, new Vector3(0.25f, 3.3f, 10f), wall);
        CreateRoomBlock(room.transform, "Completion Right Wall", completionRoomCenter + Vector3.right * 6f + Vector3.up * 1.65f, new Vector3(0.25f, 3.3f, 10f), wall);

        var sign = new GameObject("Alpha Test Complete Message");
        sign.transform.position = completionRoomCenter + Vector3.forward * 4.82f + Vector3.up * 2.15f;
        sign.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        var text = sign.AddComponent<TextMesh>();
        text.text = "YOUVE COMPLETED THE ALPHA TEST!!1!11!";
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.characterSize = 0.18f;
        text.fontSize = 72;
        text.color = Color.white;
    }

    private static void CreateRoomBlock(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, true);
        block.transform.position = position;
        block.transform.localScale = scale;
        block.GetComponent<Renderer>().sharedMaterial = material;
    }

    private void CreateCounter()
    {
        EnsureCounterAnchor();
        var counter = new GameObject("Maze Tag Counter");
        counterText = counter.AddComponent<TextMesh>();
        counterText.anchor = TextAnchor.UpperLeft;
        counterText.alignment = TextAlignment.Left;
        counterText.characterSize = 0.04f;
        counterText.fontSize = 96;
        counterText.color = new Color(0.95f, 0.96f, 0.88f);
        counterText.richText = false;
        counterText.text = "МЕТКИ / TAGS: " + tags + "/" + TagsRequired;
        counterText.GetComponent<Renderer>().sortingOrder = 100;
        if (counterAnchor != null)
            AttachCounterToView(counterAnchor);
    }

    private void EnsureCounterAnchor()
    {
        Camera viewCamera = Camera.main;
        if (viewCamera == null)
        {
            Camera[] cameras = FindObjectsOfType<Camera>();
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null && cameras[i].isActiveAndEnabled)
                {
                    viewCamera = cameras[i];
                    break;
                }
            }
        }

        Transform desiredAnchor = viewCamera != null ? viewCamera.transform : null;
        if (desiredAnchor == null)
        {
            NetworkApe local = NetworkApe.Local;
            if (local != null && local.head != null)
                desiredAnchor = local.head;
        }
        if (desiredAnchor == null)
            desiredAnchor = playerRoot;

        if (desiredAnchor != null && desiredAnchor != counterAnchor)
        {
            counterAnchor = desiredAnchor;
            if (counterText != null)
                AttachCounterToView(counterAnchor);
        }
    }

    private void AttachCounterToView(Transform anchor)
    {
        counterText.transform.SetParent(anchor, false);
        // Fixed in headset view, comfortably inside the left side of the display.
        counterText.transform.localPosition = new Vector3(-0.62f, 0.42f, 1.25f);
        counterText.transform.localRotation = Quaternion.identity;
        counterText.transform.localScale = Vector3.one;
    }

    private void RefreshCounter()
    {
        if (counterText == null) return;
        counterText.text = unlocked ? "МЕТКИ / TAGS: 15/15 - EXIT OPEN" : "МЕТКИ / TAGS: " + tags + "/" + TagsRequired;
    }
}