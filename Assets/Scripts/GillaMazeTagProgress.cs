using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>Counts local hand-to-player touches and unlocks the maze exit at 15 tags.</summary>
public sealed class GillaMazeTagProgress : MonoBehaviour
{
    private const int TagsRequired = 15;
    private const float TouchDistance = 0.38f;
    private const float RetagCooldown = 1.5f;
    private const string SaveKey = "Gilla.Maze.Tags";

    private readonly Dictionary<NetworkApe, float> nextTagTime = new Dictionary<NetworkApe, float>();
    private Transform playerRoot;
    private Collider exitBarrier;
    private Renderer exitVisual;
    private TextMesh counterText;
    private int tags;
    private bool unlocked;

    public void Initialize(Transform localPlayer, Collider barrier, Renderer visual)
    {
        playerRoot = localPlayer;
        exitBarrier = barrier;
        exitVisual = visual;
        tags = Mathf.Clamp(PlayerPrefs.GetInt(SaveKey, 0), 0, TagsRequired);
        unlocked = tags >= TagsRequired;
        UpdateExit();
        CreateCounter();
        RefreshCounter();
    }

    private void Update()
    {
        if (playerRoot == null) return;
        if (!unlocked) CheckForTags();
        RefreshCounter();
    }

    private void CheckForTags()
    {
        NetworkApe localApe = null;
        for (int i = NetworkApe.All.Count - 1; i >= 0; i--)
        {
            NetworkApe candidate = NetworkApe.All[i];
            if (candidate == null || candidate.Object == null || !candidate.Object.IsValid) continue;
            if (candidate.Object.HasInputAuthority)
            {
                localApe = candidate;
                break;
            }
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
            {
                if (localHands[h] == null) continue;
                for (int t = 0; t < targets.Length; t++)
                {
                    if (targets[t] == null) continue;
                    if ((localHands[h].position - targets[t].position).sqrMagnitude <= TouchDistance * TouchDistance)
                    {
                        touched = true;
                        break;
                    }
                }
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
            Debug.Log("[Gilla Maze] 15 tags reached. The exit is unlocked.");
        }
        RefreshCounter();
    }

    private void UpdateExit()
    {
        if (exitBarrier != null) exitBarrier.enabled = !unlocked;
        if (exitVisual != null) exitVisual.enabled = !unlocked;
    }

    private void CreateCounter()
    {
        Transform anchor = playerRoot;
        Camera[] cameras = playerRoot.GetComponentsInChildren<Camera>(true);
        if (cameras.Length > 0) anchor = cameras[0].transform;

        var counter = new GameObject("Maze Tag Counter");
        counter.transform.SetParent(anchor, false);
        counter.transform.localPosition = new Vector3(0f, -0.18f, 0.72f);
        counter.transform.localRotation = Quaternion.identity;
        counterText = counter.AddComponent<TextMesh>();
        counterText.anchor = TextAnchor.MiddleCenter;
        counterText.alignment = TextAlignment.Center;
        counterText.characterSize = 0.035f;
        counterText.fontSize = 64;
        counterText.color = new Color(0.88f, 0.9f, 0.82f);
        counterText.richText = false;
    }

    private void RefreshCounter()
    {
        if (counterText == null) return;
        counterText.text = unlocked ? "TAGS: 15 / 15  -  EXIT OPEN" : "TAGS: " + tags + " / " + TagsRequired;
    }
}