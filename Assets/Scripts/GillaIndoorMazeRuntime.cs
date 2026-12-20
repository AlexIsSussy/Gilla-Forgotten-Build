using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Replaces the original Gilla_NewBase environment with a lightweight,
/// deterministic indoor concrete maze at runtime. Player/network objects are
/// left untouched; the maze is centered on the scene's existing Player spawn.
/// </summary>
public sealed class GillaIndoorMazeRuntime : MonoBehaviour
{
    private const int Size = 15;
    private const float Cell = 4.2f;
    private const float WallHeight = 3.45f;
    private const float WallThickness = 0.24f;

    private static bool subscribed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        if (subscribed) return;
        subscribed = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Main") return;
        var host = new GameObject("Gilla_IndoorMaze_Runtime");
        DontDestroyOnLoad(host);
        host.AddComponent<GillaIndoorMazeRuntime>();
    }

    private IEnumerator Start()
    {
        // Allow the original scene objects and local player rig to initialize.
        yield return null;
        yield return null;

        if (GameObject.Find("Gilla_IndoorMaze_Generated") != null) yield break;

        var oldMap = GameObject.Find("Gilla_NewBase");
        var player = GameObject.Find("Player");
        if (oldMap == null || player == null)
        {
            Debug.LogError("[Gilla Maze] Could not find Gilla_NewBase or Player; leaving the original map enabled.");
            Destroy(gameObject);
            yield break;
        }

        // Hide the old world and monster container. Keep Player, Network,
        // and unrelated core game systems active.
        string[] oldWorldRoots =
        {
            "Gilla_NewBase",
            "Places",
            "Ambience",
            "Mirror",
            "ModeBoardFit",
            "BoardFit",
            "ShopFit",
            "RecyclerFit",
            "DiscordStandFit",
            "BuddyApe",
            "HaloFit",
            "Crate",
            "Atmosphere",
            "LightProbes",
            "NewBaseDevices",
            "Monsters",
            "ModMenu",
            "ModMenuCanvas",
            "ModMenuRoot",
            "Cosmetics",
            "CosmeticStand",
            "PlayerCosmetics",
            "Props",
            "Decorations",
            "EnvironmentProps",
            "LobbyProps",
            "MapProps",
            "Furniture",
            "SpawnDecor",
            "Shop",
            "ShopRoot",
            "Boards",
            "Signs",
            "Portals",
            "Teleports",
            "Vehicles",
            "NPCs"
        };

        foreach (string rootName in oldWorldRoots)
        {
            var oldRoot = GameObject.Find(rootName);
            if (oldRoot != null) oldRoot.SetActive(false);
        }

        // Runtime-generated maze walls must not be removed by the scene's
        // baked occlusion data. Disable occlusion culling on every active
        // camera so the maze remains consistently visible in VR.
        Camera[] cameras = Camera.allCameras;
        foreach (Camera camera in cameras)
        {
            if (camera != null) camera.useOcclusionCulling = false;
        }

        // Some optional mods/UI props are separate scene roots rather than
        // children of the original map. Hide the mod-menu objects by name.
        GameObject[] sceneObjects = FindObjectsOfType<GameObject>(true);
        foreach (GameObject sceneObject in sceneObjects)
        {
            if (sceneObject == null || !sceneObject.scene.IsValid()) continue;
            string objectName = sceneObject.name.Replace(" ", "").Replace("_", "").ToLowerInvariant();
            if (objectName.Contains("modmenu") || objectName.Contains("modmenucanvas") ||
                objectName.Contains("cosmetic") || objectName.Contains("shop") ||
                objectName.Contains("board") || objectName.Contains("stand") ||
                objectName.Contains("mirror") || objectName.Contains("crate") ||
                objectName.Contains("furniture") || objectName.Contains("decoration") ||
                objectName.Contains("prop") || objectName.Contains("portal") ||
                objectName.Contains("teleport") || objectName.Contains("sign") ||
                objectName.Contains("vehicle") || objectName.Contains("npc"))
                sceneObject.SetActive(false);
        }

        BuildMaze(player.transform.position);
        Debug.Log("[Gilla Maze] Original map hidden; generated indoor maze created with occlusion culling disabled.");
    }

    private static void BuildMaze(Vector3 playerPosition)
    {
        var root = new GameObject("Gilla_IndoorMaze_Generated");
        root.transform.position = Vector3.zero;

        var concrete = MakeMaterial("Maze Concrete", new Color(0.30f, 0.31f, 0.30f));
        var concreteAlt = MakeMaterial("Maze Concrete Variation", new Color(0.25f, 0.27f, 0.26f));
        var floorMat = MakeMaterial("Maze Floor", new Color(0.19f, 0.20f, 0.19f));
        var ceilingMat = MakeMaterial("Maze Ceiling", new Color(0.16f, 0.17f, 0.16f));
        var lampMat = MakeMaterial("Maze Fluorescent", new Color(0.62f, 0.68f, 0.58f), true);

        var origin = new Vector3(
            playerPosition.x - (Size / 2) * Cell - Cell * 0.5f,
            playerPosition.y,
            playerPosition.z - (Size / 2) * Cell - Cell * 0.5f);

        // DFS carve: every cell is reachable, with many turns and dead ends.
        var visited = new bool[Size, Size];
        var openings = new bool[Size, Size, 4]; // north, east, south, west
        var stack = new System.Collections.Generic.Stack<Vector2Int>();
        var rng = new System.Random(240619);
        var start = new Vector2Int(Size / 2, Size / 2);
        visited[start.x, start.y] = true;
        stack.Push(start);
        var dx = new[] { 0, 1, 0, -1 };
        var dz = new[] { 1, 0, -1, 0 };

        while (stack.Count > 0)
        {
            var current = stack.Peek();
            var choices = new System.Collections.Generic.List<int>(4);
            for (int d = 0; d < 4; d++)
            {
                int nx = current.x + dx[d], nz = current.y + dz[d];
                if (nx >= 0 && nx < Size && nz >= 0 && nz < Size && !visited[nx, nz])
                    choices.Add(d);
            }
            if (choices.Count == 0) { stack.Pop(); continue; }

            int direction = choices[rng.Next(choices.Count)];
            int nextX = current.x + dx[direction];
            int nextZ = current.y + dz[direction];
            openings[current.x, current.y, direction] = true;
            openings[nextX, nextZ, (direction + 2) % 4] = true;
            visited[nextX, nextZ] = true;
            stack.Push(new Vector2Int(nextX, nextZ));
        }

        CreateBlock(root.transform, "Concrete Floor",
            origin + new Vector3(Size * Cell * 0.5f, -0.16f, Size * Cell * 0.5f),
            new Vector3(Size * Cell, 0.32f, Size * Cell), floorMat);

        CreateBlock(root.transform, "Low Ceiling",
            origin + new Vector3(Size * Cell * 0.5f, WallHeight + 0.18f, Size * Cell * 0.5f),
            new Vector3(Size * Cell, 0.28f, Size * Cell), ceilingMat);

        for (int x = 0; x < Size; x++)
        {
            for (int z = 0; z < Size; z++)
            {
                Vector3 center = origin + new Vector3((x + 0.5f) * Cell, 0f, (z + 0.5f) * Cell);
                var wallMat = ((x * 7 + z * 11) % 5 == 0) ? concreteAlt : concrete;

                if (x == 0 || !openings[x, z, 3])
                    CreateBlock(root.transform, "West Wall", center + Vector3.left * (Cell * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                        new Vector3(WallThickness, WallHeight, Cell), wallMat);
                if (z == 0 || !openings[x, z, 2])
                    CreateBlock(root.transform, "South Wall", center + Vector3.back * (Cell * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                        new Vector3(Cell, WallHeight, WallThickness), wallMat);
                if (x == Size - 1)
                    CreateBlock(root.transform, "East Boundary", center + Vector3.right * (Cell * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                        new Vector3(WallThickness, WallHeight, Cell), wallMat);
                if (z == Size - 1)
                    CreateBlock(root.transform, "North Boundary", center + Vector3.forward * (Cell * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                        new Vector3(Cell, WallHeight, WallThickness), wallMat);
            }
        }

        // Sparse fluorescent fixtures and inexpensive non-shadowing lights.
        for (int x = 1; x < Size; x += 4)
        for (int z = 1; z < Size; z += 4)
        {
            Vector3 p = origin + new Vector3((x + 0.5f) * Cell, WallHeight - 0.16f, (z + 0.5f) * Cell);
            CreateBlock(root.transform, "Fluorescent Fixture", p,
                new Vector3(1.25f, 0.07f, 0.22f), lampMat);
            var lightObject = new GameObject("Sickly Fluorescent Light");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.position = p + Vector3.down * 0.25f;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.72f, 0.82f, 0.68f);
            light.intensity = 1.15f;
            light.range = 8.5f;
            light.shadows = LightShadows.None;
        }

        // Keep the maze empty: no crates, furniture, or decorative props.
    }

    private static Material MakeMaterial(string name, Color color, bool emissive = false)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = new Material(shader) { name = name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (emissive && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.6f);
        }
        return material;
    }

    private static void CreateBlock(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = name;
        block.transform.SetParent(parent, true);
        block.transform.position = position;
        block.transform.localScale = scale;
        var renderer = block.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}