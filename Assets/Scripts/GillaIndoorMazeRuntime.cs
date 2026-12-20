using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

///
/// Replaces the original Gilla_NewBase environment with a lightweight,
/// deterministic indoor concrete maze at runtime. Player/network objects are
/// left untouched; the maze is centered on the scene's existing Player spawn.
///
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

        string[] oldWorldRoots =
        {
            "Gilla_NewBase", "Places", "Ambience", "Mirror", "ModeBoardFit",
            "BoardFit", "ShopFit", "RecyclerFit", "DiscordStandFit", "BuddyApe",
            "HaloFit", "Crate", "Atmosphere", "LightProbes", "NewBaseDevices",
            "Monsters", "ModMenu", "ModMenuCanvas", "ModMenuRoot", "Cosmetics",
            "CosmeticStand", "PlayerCosmetics", "Props", "Decorations",
            "EnvironmentProps", "LobbyProps", "MapProps", "Furniture",
            "SpawnDecor", "Shop", "ShopRoot", "Boards", "Signs", "Portals",
            "Teleports", "Vehicles", "NPCs"
        };

        foreach (string rootName in oldWorldRoots)
        {
            var oldRoot = GameObject.Find(rootName);
            if (oldRoot != null) oldRoot.SetActive(false);
        }

        Camera[] cameras = Camera.allCameras;
        foreach (Camera camera in cameras)
        {
            if (camera != null) camera.useOcclusionCulling = false;
        }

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
        Debug.Log("[Gilla Maze] Original map hidden; generated textured concrete maze created.");
    }

    private static void BuildMaze(Vector3 playerPosition)
    {
        var root = new GameObject("Gilla_IndoorMaze_Generated");
        root.transform.position = Vector3.zero;

        // One small, generated texture is shared by every concrete wall.
        // This avoids external asset dependencies and keeps Quest memory use low.
        Texture2D concreteTexture = CreateConcreteTexture();
        var concrete = MakeMaterial("Maze Textured Concrete", new Color(0.78f, 0.78f, 0.75f), concreteTexture);
        var concreteAlt = MakeMaterial("Maze Textured Concrete Variation", new Color(0.66f, 0.68f, 0.66f), concreteTexture);
        var floorMat = MakeMaterial("Maze Floor", new Color(0.19f, 0.20f, 0.19f));
        var ceilingMat = MakeMaterial("Maze Ceiling", new Color(0.16f, 0.17f, 0.16f));
        var lampMat = MakeMaterial("Maze Fluorescent", new Color(0.62f, 0.68f, 0.58f), null, true);

        // Keep the original player spawn inside a dedicated safe lobby.
        // The maze begins beyond the lobby and connects through one corridor.
        BuildSafeLobby(root.transform, playerPosition, concrete, floorMat, ceilingMat, lampMat);

        const float MazeOffset = 16f;
        var mazeCenter = playerPosition + Vector3.forward * MazeOffset;
        var origin = new Vector3(
            mazeCenter.x - (Size / 2) * Cell - Cell * 0.5f,
            playerPosition.y,
            mazeCenter.z - (Size / 2) * Cell - Cell * 0.5f);

        var visited = new bool[Size, Size];
        var openings = new bool[Size, Size, 4];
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

        // Guarantee a doorway from the entrance corridor into the maze.
        openings[start.x, start.y, 2] = true;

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
    }

    private static void BuildSafeLobby(Transform root, Vector3 spawn, Material wallMat, Material floorMat, Material ceilingMat, Material lampMat)
    {
        const float width = 12f;
        const float depth = 10f;
        const float height = WallHeight;
        const float thickness = WallThickness;
        const float doorway = 3.8f;

        // Floor and ceiling surround the existing player spawn.
        CreateBlock(root, "Safe Lobby Floor", spawn + Vector3.down * 0.16f,
            new Vector3(width, 0.32f, depth), floorMat);
        CreateBlock(root, "Safe Lobby Ceiling", spawn + Vector3.up * (height + 0.18f),
            new Vector3(width, 0.28f, depth), ceilingMat);

        // Side walls and rear wall.
        CreateBlock(root, "Safe Lobby Left Wall", spawn + Vector3.left * (width * 0.5f) + Vector3.up * (height * 0.5f),
            new Vector3(thickness, height, depth), wallMat);
        CreateBlock(root, "Safe Lobby Right Wall", spawn + Vector3.right * (width * 0.5f) + Vector3.up * (height * 0.5f),
            new Vector3(thickness, height, depth), wallMat);
        CreateBlock(root, "Safe Lobby Rear Wall", spawn + Vector3.back * (depth * 0.5f) + Vector3.up * (height * 0.5f),
            new Vector3(width, height, thickness), wallMat);

        // Front wall has a wide central opening into the entrance hallway.
        float sideWidth = (width - doorway) * 0.5f;
        Vector3 frontCenter = spawn + Vector3.forward * (depth * 0.5f) + Vector3.up * (height * 0.5f);
        CreateBlock(root, "Safe Lobby Front Left", frontCenter + Vector3.left * ((doorway + sideWidth) * 0.5f),
            new Vector3(sideWidth, height, thickness), wallMat);
        CreateBlock(root, "Safe Lobby Front Right", frontCenter + Vector3.right * ((doorway + sideWidth) * 0.5f),
            new Vector3(sideWidth, height, thickness), wallMat);

        // Hallway leads from the lobby doorway to the south opening of the maze's center cell.
        float hallStart = depth * 0.5f;
        float hallEnd = 13.9f;
        float hallLength = hallEnd - hallStart;
        float hallCenter = (hallStart + hallEnd) * 0.5f;
        CreateBlock(root, "Maze Entrance Hall Left", spawn + new Vector3(-doorway * 0.5f, height * 0.5f, hallCenter),
            new Vector3(thickness, height, hallLength), wallMat);
        CreateBlock(root, "Maze Entrance Hall Right", spawn + new Vector3(doorway * 0.5f, height * 0.5f, hallCenter),
            new Vector3(thickness, height, hallLength), wallMat);

        // Simple readable signs; no Canvas or extra UI dependencies.
        CreateWorldLabel(root, "SAFE ZONE Sign", "SAFE ZONE", spawn + new Vector3(0f, 2.35f, -4.75f), 0.42f);
        CreateWorldLabel(root, "MAZE ENTRANCE Sign", "MAZE ENTRANCE", spawn + new Vector3(0f, 2.35f, 4.65f), 0.30f);

        var lobbyLightObject = new GameObject("Safe Lobby Light");
        lobbyLightObject.transform.SetParent(root, false);
        lobbyLightObject.transform.position = spawn + new Vector3(0f, height - 0.35f, 0f);
        var lobbyLight = lobbyLightObject.AddComponent<Light>();
        lobbyLight.type = LightType.Point;
        lobbyLight.color = new Color(0.88f, 0.91f, 1f);
        lobbyLight.intensity = 1.6f;
        lobbyLight.range = 13f;
        lobbyLight.shadows = LightShadows.None;

        CreateBlock(root, "Safe Lobby Light Fixture", spawn + new Vector3(0f, height - 0.16f, 0f),
            new Vector3(1.5f, 0.07f, 0.28f), lampMat);

        // Industrial safe-room dressing. Keep the center and doorway clear for spawning.
        var darkMetal = MakeMaterial("Lobby Dark Metal", new Color(0.12f, 0.15f, 0.15f));
        var wornMetal = MakeMaterial("Lobby Worn Metal", new Color(0.34f, 0.37f, 0.35f));
        var warningYellow = MakeMaterial("Lobby Warning Yellow", new Color(0.78f, 0.56f, 0.12f));
        var mutedRed = MakeMaterial("Lobby Warning Red", new Color(0.48f, 0.12f, 0.09f));
        var paper = MakeMaterial("Lobby Notice Paper", new Color(0.72f, 0.70f, 0.60f));

        // Wall-mounted equipment cabinet on the rear wall.
        Vector3 cabinet = spawn + new Vector3(-3.7f, 1.05f, -4.55f);
        CreateBlock(root, "Safe Room Equipment Cabinet", cabinet,
            new Vector3(1.45f, 2.1f, 0.62f), darkMetal);
        CreateBlock(root, "Cabinet Door", cabinet + Vector3.forward * 0.33f,
            new Vector3(1.28f, 1.88f, 0.045f), wornMetal);
        CreateBlock(root, "Cabinet Handle", cabinet + new Vector3(0.48f, 0f, 0.38f),
            new Vector3(0.06f, 0.42f, 0.05f), warningYellow);
        CreateWorldLabel(root, "Cabinet Label", "SUPPLIES", cabinet + new Vector3(0f, 0.72f, 0.37f), 0.13f);

        // Simple bench against the opposite rear corner.
        Vector3 bench = spawn + new Vector3(3.45f, 0.55f, -3.65f);
        CreateBlock(root, "Lobby Bench Seat", bench,
            new Vector3(2.5f, 0.18f, 0.72f), wornMetal);
        CreateBlock(root, "Lobby Bench Back", bench + new Vector3(0f, 0.58f, -0.27f),
            new Vector3(2.5f, 0.9f, 0.14f), darkMetal);
        for (int leg = -1; leg <= 1; leg += 2)
            CreateBlock(root, "Lobby Bench Leg", bench + new Vector3(leg * 0.92f, -0.31f, 0f),
                new Vector3(0.12f, 0.62f, 0.58f), darkMetal);

        // Wall notice and warning panels.
        Vector3 notice = spawn + new Vector3(-1.8f, 1.95f, -4.82f);
        CreateBlock(root, "Safe Room Notice Board", notice,
            new Vector3(2.15f, 1.15f, 0.09f), darkMetal);
        CreateBlock(root, "Safe Room Notice Sheet", notice + Vector3.forward * 0.06f,
            new Vector3(1.85f, 0.88f, 0.035f), paper);
        CreateWorldLabel(root, "Notice Header", "NOTICE", notice + new Vector3(0f, 0.28f, 0.09f), 0.17f);
        CreateWorldLabel(root, "Notice Text", "STAY TOGETHER", notice + new Vector3(0f, -0.12f, 0.09f), 0.10f);

        // Exposed utility pipes running high along both side walls.
        for (int side = -1; side <= 1; side += 2)
        {
            CreateBlock(root, "Lobby Utility Pipe", spawn + new Vector3(side * 5.55f, 2.95f, 0f),
                new Vector3(0.13f, 0.13f, 8.8f), wornMetal);
            for (int z = -3; z <= 3; z += 3)
                CreateBlock(root, "Pipe Wall Bracket", spawn + new Vector3(side * 5.55f, 2.78f, z),
                    new Vector3(0.24f, 0.32f, 0.18f), darkMetal);
        }

        // Yellow/black-style threshold markers before the entrance, away from the spawn point.
        for (int stripe = -2; stripe <= 2; stripe++)
        {
            CreateBlock(root, "Entrance Floor Warning Stripe",
                spawn + new Vector3(stripe * 0.62f, 0.012f, 3.75f),
                new Vector3(0.28f, 0.025f, 0.72f), stripe % 2 == 0 ? warningYellow : darkMetal);
        }

        // Small red emergency indicator beside the entrance.
        Vector3 alarm = spawn + new Vector3(5.55f, 2.25f, 3.4f);
        CreateBlock(root, "Emergency Alarm Housing", alarm,
            new Vector3(0.34f, 0.42f, 0.18f), darkMetal);
        CreateBlock(root, "Emergency Alarm Lens", alarm + Vector3.forward * 0.11f,
            new Vector3(0.22f, 0.25f, 0.06f), mutedRed);
        CreateWorldLabel(root, "Alarm Label", "ALARM", alarm + new Vector3(-0.55f, -0.32f, 0.12f), 0.10f);
    }

    private static void CreateWorldLabel(Transform parent, string objectName, string text, Vector3 position, float characterSize)
    {
        var label = new GameObject(objectName);
        label.transform.SetParent(parent, false);
        label.transform.position = position;
        label.transform.rotation = Quaternion.identity;
        var mesh = label.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.characterSize = characterSize;
        mesh.fontSize = 64;
        mesh.color = Color.white;
    }

    private static Texture2D CreateConcreteTexture()
    {
        const int resolution = 128;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGB24, false);
        texture.name = "Generated Rough Concrete";
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Bilinear;
        texture.anisoLevel = 2;

        var pixels = new Color[resolution * resolution];
        var rng = new System.Random(481516);
        float[,] coarseNoise = new float[17, 17];
        for (int y = 0; y < 17; y++)
        for (int x = 0; x < 17; x++)
            coarseNoise[x, y] = (float)rng.NextDouble();

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float broad = coarseNoise[x / 8, y / 8];
                float grain = (float)rng.NextDouble();
                float mottling = (broad - 0.5f) * 0.16f + (grain - 0.5f) * 0.18f;

                // Faint vertical casting marks and scattered darker pores.
                float verticalMarks = Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 0.31f + Mathf.Sin(y * 0.045f) * 2.2f)), 18f) * 0.055f;
                float pores = grain > 0.965f ? 0.10f : 0f;
                float value = Mathf.Clamp(0.57f + mottling - verticalMarks - pores, 0.25f, 0.78f);
                pixels[y * resolution + x] = new Color(value, value * 1.005f, value * 0.99f, 1f);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Material MakeMaterial(string name, Color color, Texture2D texture = null, bool emissive = false)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = new Material(shader) { name = name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (texture != null)
        {
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_BaseMap")) material.SetTextureScale("_BaseMap", new Vector2(2f, 1f));
            if (material.HasProperty("_MainTex")) material.SetTextureScale("_MainTex", new Vector2(2f, 1f));
        }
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