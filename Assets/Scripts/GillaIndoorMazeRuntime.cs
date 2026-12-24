using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

///
/// Replaces the original Gilla_NewBase environment with a lightweight,
/// deterministic indoor concrete maze at runtime. Player/network objects are
/// left untouched; the maze is centered on the scene's existing Player spawn.
///
public sealed class GillaIndoorMazeRuntime : MonoBehaviour
{
    private const int Size = 25;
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

        // Make the maze genuinely near-black. Keep lights attached to the player
        // enabled so the player's flashlight remains the primary way to see.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.0015f, 0.0015f, 0.002f);
        RenderSettings.ambientIntensity = 0.05f;
        RenderSettings.reflectionIntensity = 0f;
        RenderSettings.fog = true;
        RenderSettings.fogColor = Color.black;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.012f;

        Light[] sceneLights = FindObjectsOfType<Light>(true);
        foreach (Light sceneLight in sceneLights)
        {
            if (sceneLight == null) continue;
            if (sceneLight.transform.IsChildOf(player.transform)) continue;
            sceneLight.enabled = false;
        }

        Camera[] cameras = Camera.allCameras;
        foreach (Camera camera in cameras)
        {
            if (camera == null) continue;
            camera.useOcclusionCulling = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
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

        BuildMaze(player.transform);
        StartCoroutine(BoostPlayerFlashlights(player.transform));
        Debug.Log("[Gilla Maze] Original map hidden; generated textured concrete maze created.");
    }

    private IEnumerator BoostPlayerFlashlights(Transform playerTransform)
    {
        // Some Gilla flashlight objects are created after the scene loads, so
        // keep applying the stronger settings while the local player is present.
        while (playerTransform != null)
        {
            NetworkApe local = NetworkApe.Local;
            Light[] lights = FindObjectsOfType<Light>(true);
            foreach (Light lightSource in lights)
            {
                if (lightSource == null || lightSource.type != LightType.Spot) continue;

                bool belongsToLocalPlayer = lightSource.transform.IsChildOf(playerTransform);
                if (local != null)
                {
                    if (local.head != null && lightSource.transform.IsChildOf(local.head))
                        belongsToLocalPlayer = true;
                    if (local.leftHand != null && lightSource.transform.IsChildOf(local.leftHand))
                        belongsToLocalPlayer = true;
                    if (local.rightHand != null && lightSource.transform.IsChildOf(local.rightHand))
                        belongsToLocalPlayer = true;
                }
                if (!belongsToLocalPlayer) continue;

                lightSource.enabled = true;
                lightSource.intensity = Mathf.Max(lightSource.intensity, 3.5f);
                lightSource.range = Mathf.Max(lightSource.range, 32f);
                lightSource.spotAngle = Mathf.Max(lightSource.spotAngle, 70f);
                lightSource.innerSpotAngle = Mathf.Max(lightSource.innerSpotAngle, 32f);
                lightSource.shadows = LightShadows.None;
            }

            yield return new WaitForSeconds(0.75f);
        }
    }

    private static void BuildMaze(Transform playerTransform)
    {
        Vector3 lobbySpawn = playerTransform.position;
        var root = new GameObject("Gilla_IndoorMaze_Generated");
        root.transform.position = Vector3.zero;

        Texture2D concreteTexture = CreateConcreteTexture();
        var concrete = MakeMaterial("Maze Textured Concrete", new Color(0.20f, 0.20f, 0.19f), concreteTexture);
        var concreteAlt = MakeMaterial("Maze Concrete Water Damage", new Color(0.12f, 0.13f, 0.13f), concreteTexture);
        var floorMat = MakeMaterial("Worn Industrial Metal Floor", new Color(0.12f, 0.13f, 0.14f), CreateMetalFloorTexture());
        var ceilingMat = MakeMaterial("Rough Concrete Ceiling", new Color(0.11f, 0.12f, 0.12f), concreteTexture);
        var lampMat = MakeMaterial("Dead Fluorescent Housing", new Color(0.075f, 0.085f, 0.075f), null, false);
        var rustMat = MakeMaterial("Old Rusted Metal", new Color(0.18f, 0.075f, 0.045f));

        // The maze begins directly beyond the safe room's long entrance corridor.
        // Its south doorway is deliberately aligned with the corridor center.
        var origin = new Vector3(
            lobbySpawn.x - (Size * Cell * 0.5f),
            lobbySpawn.y,
            lobbySpawn.z + 13.9f);

        var openings = new bool[Size, Size, 4];
        var visited = new bool[Size, Size];
        var stack = new System.Collections.Generic.Stack<Vector2Int>();
        var rng = new System.Random(240619);
        var start = new Vector2Int(Size / 2, 0);
        visited[start.x, start.y] = true;
        stack.Push(start);
        int[] dx = { 0, 1, 0, -1 };
        int[] dz = { 1, 0, -1, 0 };

        // Randomized depth-first carving creates the main connected route network.
        while (stack.Count > 0)
        {
            Vector2Int current = stack.Peek();
            var choices = new System.Collections.Generic.List<int>(4);
            for (int direction = 0; direction < 4; direction++)
            {
                int nx = current.x + dx[direction];
                int nz = current.y + dz[direction];
                if (nx >= 0 && nx < Size && nz >= 0 && nz < Size && !visited[nx, nz])
                    choices.Add(direction);
            }

            if (choices.Count == 0)
            {
                stack.Pop();
                continue;
            }

            int chosen = choices[rng.Next(choices.Count)];
            int nextX = current.x + dx[chosen];
            int nextZ = current.y + dz[chosen];
            openings[current.x, current.y, chosen] = true;
            openings[nextX, nextZ, (chosen + 2) % 4] = true;
            visited[nextX, nextZ] = true;
            stack.Push(new Vector2Int(nextX, nextZ));
        }

        // Add extra cross-connections so the maze has loops, alternate routes,
        // and fewer long single-file corridors.
        for (int x = 1; x < Size - 1; x++)
        for (int z = 1; z < Size - 1; z++)
        {
            if (rng.NextDouble() > 0.17) continue;
            int direction = rng.Next(0, 2);
            int nx = x + (direction == 0 ? 1 : 0);
            int nz = z + (direction == 1 ? 1 : 0);
            openings[x, z, direction == 0 ? 1 : 0] = true;
            openings[nx, nz, direction == 0 ? 3 : 2] = true;
        }

        // Carve several broad rooms into the same connected passage network.
        CarveRoom(openings, 11, 10, 3);
        CarveRoom(openings, 4, 6, 2);
        CarveRoom(openings, 18, 5, 2);
        CarveRoom(openings, 5, 18, 2);
        CarveRoom(openings, 18, 18, 2);

        // The south edge opens into the safe-room corridor.
        openings[start.x, start.y, 2] = true;

        CreateBlock(root.transform, "Maze Concrete Floor",
            origin + new Vector3(Size * Cell * 0.5f, -0.16f, Size * Cell * 0.5f),
            new Vector3(Size * Cell, 0.32f, Size * Cell), floorMat);
        CreateBlock(root.transform, "Maze Low Ceiling",
            origin + new Vector3(Size * Cell * 0.5f, WallHeight + 0.18f, Size * Cell * 0.5f),
            new Vector3(Size * Cell, 0.28f, Size * Cell), ceilingMat);

        // Generate each shared wall once. Openings are shared by both cells,
        // keeping every branch physically connected and preventing false walls.
        for (int x = 0; x < Size; x++)
        for (int z = 0; z < Size; z++)
        {
            Vector3 center = origin + new Vector3((x + 0.5f) * Cell, 0f, (z + 0.5f) * Cell);
            Material wallMat = ((x * 7 + z * 11) % 5 == 0) ? concreteAlt : concrete;

            if (!openings[x, z, 3])
                CreateBlock(root.transform, "Maze West Wall",
                    center + Vector3.left * (Cell * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                    new Vector3(WallThickness, WallHeight, Cell), wallMat);
            if (!openings[x, z, 2])
                CreateBlock(root.transform, "Maze South Wall",
                    center + Vector3.back * (Cell * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                    new Vector3(Cell, WallHeight, WallThickness), wallMat);

            if (x == Size - 1 && z != Size / 2)
                CreateBlock(root.transform, "Maze East Boundary",
                    center + Vector3.right * (Cell * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                    new Vector3(WallThickness, WallHeight, Cell), wallMat);
            if (z == Size - 1)
                CreateBlock(root.transform, "Maze North Boundary",
                    center + Vector3.forward * (Cell * 0.5f) + Vector3.up * (WallHeight * 0.5f),
                    new Vector3(Cell, WallHeight, WallThickness), wallMat);
        }

        // Broad rooms receive broken pillars, wall ribs and sparse sickly lights.
        int[,] roomCenters = { { 12, 11 }, { 4, 6 }, { 18, 5 }, { 5, 18 }, { 18, 18 } };
        for (int room = 0; room < roomCenters.GetLength(0); room++)
        {
            int cx = roomCenters[room, 0];
            int cz = roomCenters[room, 1];
            Vector3 roomCenter = origin + new Vector3((cx + 0.5f) * Cell, 0f, (cz + 0.5f) * Cell);
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 pillar = roomCenter + new Vector3(sx * Cell * 1.05f, WallHeight * 0.5f, sz * Cell * 1.05f);
                CreateBlock(root.transform, "Damaged Room Support", pillar,
                    new Vector3(0.34f, WallHeight, 0.34f), rustMat);
            }

            if (room % 2 == 0)
            {
                Vector3 fixture = roomCenter + Vector3.up * (WallHeight - 0.16f);
                CreateBlock(root.transform, "Buzzing Fluorescent Fixture", fixture,
                    new Vector3(1.55f, 0.07f, 0.28f), lampMat);
                var lightObject = new GameObject("Faint Green Room Light");
                lightObject.transform.SetParent(root.transform, false);
                lightObject.transform.position = fixture + Vector3.down * 0.25f;
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.68f, 0.78f, 0.62f);
                light.intensity = 0.48f;
                light.range = 7.5f;
                light.shadows = LightShadows.None;
            }
        }

        // A few isolated ceiling fixtures hint at distant rooms without making
        // the dark maze easy to navigate.
        for (int x = 3; x < Size; x += 8)
        for (int z = 3; z < Size; z += 8)
        {
            Vector3 p = origin + new Vector3((x + 0.5f) * Cell, WallHeight - 0.16f, (z + 0.5f) * Cell);
            CreateBlock(root.transform, "Dead Fluorescent Fixture", p,
                new Vector3(1.1f, 0.07f, 0.2f), lampMat);
        }

        // Keep the player in the safe lobby; the entrance corridor leads directly
        // into the first maze cell. Respawning returns them to that same connected start.
        BuildSafeLobby(root.transform, lobbySpawn, concreteAlt, floorMat, ceilingMat, lampMat);
        Vector3 lobbyFacing = Vector3.forward;
        var fallRespawn = playerTransform.GetComponent<FallRespawn>();
        if (fallRespawn != null)
            fallRespawn.SetSpawn(lobbySpawn, lobbyFacing);

        // Locked exit on the far east boundary, reached through the connected maze.
        Vector3 exitCenter = origin + new Vector3(Size * Cell, WallHeight * 0.5f, (Size / 2 + 0.5f) * Cell);
        var exitObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        exitObject.name = "Gilla_Maze_Exit_Locked";
        exitObject.transform.SetParent(root.transform, true);
        exitObject.transform.position = exitCenter;
        exitObject.transform.localScale = new Vector3(WallThickness * 1.5f, WallHeight, Cell * 0.92f);
        var exitRenderer = exitObject.GetComponent<Renderer>();
        exitRenderer.sharedMaterial = MakeMaterial("Maze Exit Warning", new Color(0.22f, 0.035f, 0.025f));
        var exitCollider = exitObject.GetComponent<Collider>();

        var tagProgressObject = new GameObject("Gilla_Maze_Tag_Progress");
        tagProgressObject.transform.SetParent(root.transform, true);
        tagProgressObject.AddComponent<GillaMazeTagProgress>().Initialize(
            playerTransform, exitCollider, exitRenderer, exitCenter + Vector3.right * 16f);

        var monsterObject = new GameObject("Gilla_Analog_Broadcast_Monster");
        monsterObject.transform.SetParent(root.transform, true);
        var monster = monsterObject.AddComponent<GillaAnalogBroadcastMonster>();
        monster.Initialize(playerTransform, origin, openings, start);
    }

    private static void CarveRoom(bool[,,] openings, int centerX, int centerZ, int radius)
    {
        for (int x = centerX - radius; x <= centerX + radius; x++)
        for (int z = centerZ - radius; z <= centerZ + radius; z++)
        {
            if (x < 0 || x >= Size || z < 0 || z >= Size) continue;
            if (x < centerX + radius)
            {
                openings[x, z, 1] = true;
                openings[x + 1, z, 3] = true;
            }
            if (z < centerZ + radius)
            {
                openings[x, z, 0] = true;
                openings[x, z + 1, 2] = true;
            }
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
        CreateBlock(root, "Maze Entrance Hall Floor", spawn + new Vector3(0f, -0.16f, hallCenter),
            new Vector3(doorway + 0.45f, 0.32f, hallLength), floorMat);
        CreateBlock(root, "Maze Entrance Hall Ceiling", spawn + new Vector3(0f, height + 0.18f, hallCenter),
            new Vector3(doorway + 0.45f, 0.28f, hallLength), ceilingMat);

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

    private static Texture2D CreateMetalFloorTexture()
    {
        const int resolution = 128;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGB24, false);
        texture.name = "Generated Worn Industrial Metal Plate";
        texture.wrapMode = TextureWrapMode.Repeat;
        texture.filterMode = FilterMode.Bilinear;
        texture.anisoLevel = 2;

        var pixels = new Color[resolution * resolution];
        var rng = new System.Random(271828);
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float noise = (float)rng.NextDouble();
                float brushed = Mathf.Sin(y * 0.72f + Mathf.Sin(x * 0.09f) * 1.8f) * 0.025f;
                float plateSeam = (x % 64 < 2 || y % 64 < 2) ? -0.22f : 0f;
                float bolt = 0f;
                int localX = x % 64;
                int localY = y % 64;
                if ((localX < 5 || localX > 58) && (localY < 5 || localY > 58))
                    bolt = -0.18f;
                float scratches = noise > 0.985f ? -0.16f : 0f;
                float value = Mathf.Clamp(0.48f + brushed + (noise - 0.5f) * 0.10f + plateSeam + bolt + scratches, 0.18f, 0.72f);
                pixels[y * resolution + x] = new Color(value * 0.96f, value, value * 1.03f, 1f);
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

/// <summary>
/// Lightweight corridor-aware horror creature. It uses the maze's generated
/// openings for pathfinding, so it never needs a baked NavMesh.
/// </summary>
public sealed class GillaAnalogBroadcastMonster : MonoBehaviour
{
    private const int MazeSize = 25;
    private const float CellSize = 4.2f;
    private Transform player;
    private Vector3 mazeOrigin;
    private bool[,,] passages;
    private Vector2Int entranceCell;
    private Vector2Int currentCell;
    private Vector3 floorPosition;
    private float repathTimer;
    private readonly System.Collections.Generic.List<Vector2Int> route =
        new System.Collections.Generic.List<Vector2Int>();
    private int routeIndex = 1;
    private Material bodyMaterial;
    private Material eyeMaterial;
    private AudioSource movementAudio;
    private AudioSource ambienceAudio;
    private AudioClip walkStepClip;
    private AudioClip runStepClip;
    private AudioClip distortionClip;
    private AudioClip grinnerSoundClip;
    private float footstepTimer;
    private float distortionTimer;
    private bool isRunning;
    private const float AudioRange = 46f;
    private Transform torsoVisual;
    private Transform headVisual;
    private Transform leftArmPivot;
    private Transform rightArmPivot;
    private Transform leftLegPivot;
    private Transform rightLegPivot;
    private float animationPhase;
    private bool movingThisFrame;
    private Animator grinnerAnimator;
    private Transform baseMonsterVisual;
    private Transform stolenVisual;
    private TextMesh stolenNameLabel;
    private bool fleeing;
    private float fleeUntil;
    private Vector3 fleeFrom;
    private Vector2Int fleeTargetCell;
    private bool killedLocalPlayer;
    private Canvas warningCanvas;
    private Text warningText;
    private bool warningVisible;
    private bool speechHunt;
    private float speechCheckTimer;
    private readonly float[] speechSamples = new float[128];
    private const float WarningShowDistance = 14f;
    private const float WarningHideDistance = 17f;

    public void Initialize(Transform playerTransform, Vector3 origin, bool[,,] openings, Vector2Int startCell)
    {
        player = playerTransform;
        mazeOrigin = origin;
        passages = openings;
        entranceCell = startCell;
        currentCell = new Vector2Int(startCell.x, Mathf.Min(MazeSize - 1, startCell.y + 1));
        floorPosition = new Vector3(0f, player.position.y, 0f);

        transform.position = CellCenter(currentCell);
        transform.rotation = Quaternion.LookRotation((player.position - transform.position).normalized);

        // Use Gilla's original Grinner rig and animation controller.
        GameObject grinnerPrefab = Resources.Load<GameObject>("Monster_Grinner");
        if (grinnerPrefab != null)
        {
            GameObject grinner = Instantiate(grinnerPrefab, transform);
            grinner.name = "Original Grinner - Blackout";
            baseMonsterVisual = grinner.transform;
            grinner.transform.localPosition = Vector3.zero;
            grinner.transform.localRotation = Quaternion.identity;
            grinner.transform.localScale = Vector3.one;

            // Keep the original Animator, but disable prefab gameplay/network scripts.
            foreach (MonoBehaviour behaviour in grinner.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.enabled = false;
            grinnerAnimator = grinner.GetComponentInChildren<Animator>(true);
            if (grinnerAnimator != null)
            {
                grinnerAnimator.enabled = true;
                grinnerAnimator.applyRootMotion = false;
                grinnerAnimator.SetFloat("Speed", 0f);
                grinnerAnimator.SetFloat("Pace", 1f);
            }

            // Make every visible part completely black while preserving the original rig.
            foreach (Renderer renderer in grinner.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.materials)
                {
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.black);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", Color.black);
                    if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
                    material.DisableKeyword("_EMISSION");
                }
            }
            foreach (Collider collider in grinner.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
        }
        else
        {
            Debug.LogError("[Gilla Maze] Original Grinner prefab could not be loaded from Resources.");
        }

        // Procedural 3D audio avoids external asset dependencies: distant footsteps,
        // faint broadcast breathing/static, and a harsher signal burst up close.
        movementAudio = gameObject.AddComponent<AudioSource>();
        movementAudio.playOnAwake = false;
        movementAudio.loop = false;
        movementAudio.spatialBlend = 1f;
        movementAudio.dopplerLevel = 0f;
        movementAudio.minDistance = 1.5f;
        movementAudio.maxDistance = AudioRange;
        movementAudio.rolloffMode = AudioRolloffMode.Logarithmic;
        movementAudio.volume = 0.82f;

        ambienceAudio = gameObject.AddComponent<AudioSource>();
        ambienceAudio.playOnAwake = false;
        ambienceAudio.loop = true;
        ambienceAudio.spatialBlend = 1f;
        ambienceAudio.dopplerLevel = 0f;
        ambienceAudio.minDistance = 1f;
        ambienceAudio.maxDistance = 24f;
        ambienceAudio.rolloffMode = AudioRolloffMode.Logarithmic;
        ambienceAudio.volume = 0.22f;
        // One shared eerie recording replaces every procedural Grinner sound.
        grinnerSoundClip = Resources.Load<AudioClip>("glitchy-eeerie-fx");
        if (grinnerSoundClip != null)
        {
            ambienceAudio.clip = grinnerSoundClip;
            ambienceAudio.Play();
            walkStepClip = grinnerSoundClip;
            runStepClip = grinnerSoundClip;
            distortionClip = grinnerSoundClip;
        }
        else
        {
            Debug.LogError("[Gilla Maze] GRINNERSOUND audio was not found in Assets/Resources.");
            ambienceAudio.clip = CreateBroadcastAmbience();
            ambienceAudio.Play();
            walkStepClip = CreateFootstepClip("Broadcast Heavy Footstep", 72f, 0.22f);
            runStepClip = CreateFootstepClip("Broadcast Rapid Footstep", 105f, 0.16f);
            distortionClip = CreateSignalBurst();
        }
        footstepTimer = grinnerSoundClip != null ? 1.1f : 0.8f;
        distortionTimer = 0f;

        RebuildRoute();
    }

    private GameObject Part(PrimitiveType type, string partName, Vector3 localPosition, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = partName;
        part.transform.SetParent(transform, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return part;
    }

    private Transform Limb(string partName, Vector3 from, Vector3 to, float radius)
    {
        Vector3 direction = to - from;
        var pivot = new GameObject(partName + " Pivot").transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = from;
        var limb = Part(PrimitiveType.Cylinder, partName, Vector3.zero,
            new Vector3(radius * 2f, direction.magnitude * 0.5f, radius * 2f), bodyMaterial);
        limb.transform.SetParent(pivot, false);
        limb.transform.localPosition = direction * 0.5f;
        limb.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
        return pivot;
    }

    private void UpdateListeningWarning()
    {
        Camera playerCamera = Camera.main;
        if (playerCamera == null) return;

        if (warningCanvas == null)
        {
            var canvasObject = new GameObject("Mimic Listening Warning");
            canvasObject.transform.SetParent(playerCamera.transform, false);
            canvasObject.transform.localPosition = new Vector3(0f, -0.16f, 1.15f);
            canvasObject.transform.localRotation = Quaternion.identity;
            warningCanvas = canvasObject.AddComponent<Canvas>();
            warningCanvas.renderMode = RenderMode.WorldSpace;
            warningCanvas.worldCamera = playerCamera;
            warningCanvas.sortingOrder = 50;

            var rect = warningCanvas.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(760f, 150f);
            rect.localScale = Vector3.one * 0.00115f;

            var textObject = new GameObject("Bilingual Warning Text");
            textObject.transform.SetParent(canvasObject.transform, false);
            var textRect = textObject.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            warningText = textObject.AddComponent<Text>();
            warningText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            warningText.fontSize = 48;
            warningText.alignment = TextAnchor.MiddleCenter;
            warningText.horizontalOverflow = HorizontalWrapMode.Wrap;
            warningText.verticalOverflow = VerticalWrapMode.Overflow;
            warningText.color = new Color(0.92f, 0.88f, 0.78f, 1f);
            warningText.text = "DONT SPEAK. IT IS LISTENING\nНЕ ГОВОРИ. ОНО СЛУШАЕТ.";
            warningText.enabled = false;
        }

        float distance = Vector3.Distance(player.position, transform.position);
        if (!warningVisible && distance <= WarningShowDistance)
            warningVisible = true;
        else if (warningVisible && distance >= WarningHideDistance)
            warningVisible = false;

        if (warningText != null)
            warningText.enabled = warningVisible;
    }

    private void DetectPlayerSpeech()
    {
        speechCheckTimer -= Time.deltaTime;
        if (speechCheckTimer > 0f || speechHunt) return;
        speechCheckTimer = 0.12f;

        // Read a short output window from remote Photon Voice playback. This
        // detects voice activity only; it does not record or save the samples.
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe speaker = NetworkApe.All[i];
            if (speaker == null || speaker == NetworkApe.Local || speaker.VoiceOut == null ||
                !speaker.VoiceOut.isActiveAndEnabled || !speaker.VoiceOut.isPlaying) continue;

            speaker.VoiceOut.GetOutputData(speechSamples, 0);
            float energy = 0f;
            for (int sample = 0; sample < speechSamples.Length; sample++)
                energy += speechSamples[sample] * speechSamples[sample];
            float rms = Mathf.Sqrt(energy / speechSamples.Length);
            if (rms > 0.018f)
            {
                speechHunt = true;
                fleeing = false;
                warningVisible = false;
                if (warningText != null) warningText.enabled = false;
                Debug.Log("[Gilla Mimic] Voice activity detected. The Mimic is hunting.");
                return;
            }
        }
    }

    private void AnimateMonster(float deltaTime)
    {
        if (grinnerAnimator == null) return;
        float speed = movingThisFrame ? (isRunning ? 2f : 1f) : 0f;
        grinnerAnimator.SetFloat("Speed", speed);
        grinnerAnimator.SetFloat("Pace", isRunning ? 1.35f : 1f);
    }

    private Material CreateMaterial(string materialName, Color color, bool glow = false)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var material = new Material(shader) { name = materialName };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (glow && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 2.8f);
        }
        return material;
    }

    private Vector3 CellCenter(Vector2Int cell)
    {
        return mazeOrigin + new Vector3((cell.x + 0.5f) * CellSize, floorPosition.y, (cell.y + 0.5f) * CellSize);
    }

    private void Update()
    {
        if (player == null || passages == null) return;

        UpdateListeningWarning();
        DetectPlayerSpeech();

        // The Mimic freezes while the warning is visible, as if it is listening.
        // Once it hears speech, the hunt is permanent for this round.
        if (warningVisible && !speechHunt)
        {
            movingThisFrame = false;
            isRunning = false;
            AnimateMonster(Time.deltaTime);
            return;
        }

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            RebuildRoute();
            repathTimer = 0.85f;
        }

        movingThisFrame = false;
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float playerDistance = toPlayer.magnitude;

        if (stolenNameLabel != null && Camera.main != null)
            stolenNameLabel.transform.LookAt(Camera.main.transform);

        // A visible flashlight beam makes the Mimic retreat through an open maze passage.
        Light flashlight = FindFlashlightOnMonster();
        if (!speechHunt && flashlight != null)
        {
            fleeing = true;
            fleeUntil = Time.time + 4.5f;
            fleeFrom = flashlight.transform.position;
            ChooseFleeCell(fleeFrom);
            RebuildRoute();
        }

        if (fleeing && Time.time >= fleeUntil)
        {
            fleeing = false;
            RebuildRoute();
        }

        // Touching the local player is the Mimic's kill condition.
        if (!killedLocalPlayer && playerDistance <= 1.25f)
        {
            KillLocalPlayer();
            return;
        }

        if (fleeing && !speechHunt)
        {
            if (routeIndex < route.Count)
            {
                Vector3 escapePoint = CellCenter(route[routeIndex]);
                Vector3 escapeDelta = escapePoint - transform.position;
                escapeDelta.y = 0f;
                if (escapeDelta.magnitude < 0.15f)
                {
                    currentCell = route[routeIndex];
                    routeIndex++;
                }
                else
                {
                    Vector3 escapeDirection = escapeDelta.normalized;
                    transform.position += escapeDirection * (5.2f * Time.deltaTime);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(escapeDirection), Time.deltaTime * 8f);
                    movingThisFrame = true;
                }
            }
            isRunning = true;
            AnimateMonster(Time.deltaTime);
            return;
        }

        // A nearby player causes a short, harsh radio-feedback burst, with a cooldown.
        distortionTimer -= Time.deltaTime;
        if (playerDistance < 5.5f && distortionTimer <= 0f)
        {
            movementAudio.PlayOneShot(distortionClip, Mathf.Clamp01((5.5f - playerDistance) / 5.5f) * 0.9f);
            distortionTimer = 4.2f;
        }

        if (speechHunt)
        {
            isRunning = true;
            Vector3 chaseDelta = player.position - transform.position;
            chaseDelta.y = 0f;
            if (chaseDelta.sqrMagnitude > 0.01f)
            {
                Vector3 chaseDirection = chaseDelta.normalized;
                transform.position += chaseDirection * (6.2f * Time.deltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(chaseDirection), Time.deltaTime * 8f);
                movingThisFrame = true;
            }
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                movementAudio.PlayOneShot(runStepClip, 1f);
                footstepTimer = 0.28f;
            }
            AnimateMonster(Time.deltaTime);
            return;
        }

        if (playerDistance * playerDistance < 18f)
        {
            isRunning = false;
            footstepTimer = 0.15f;
            if (toPlayer.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), Time.deltaTime * 3f);
            AnimateMonster(Time.deltaTime);
            return;
        }

        if (routeIndex < route.Count)
        {
            Vector3 destination = CellCenter(route[routeIndex]);
            Vector3 delta = destination - transform.position;
            delta.y = 0f;
            if (delta.magnitude < 0.12f)
            {
                currentCell = route[routeIndex];
                routeIndex++;
            }
            else
            {
                Vector3 direction = delta.normalized;
                isRunning = playerDistance > 13f;
                float moveSpeed = isRunning ? 3.65f : 1.65f;
                transform.position += direction * (moveSpeed * Time.deltaTime);
                movingThisFrame = true;
                if (direction.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 2.5f);

                footstepTimer -= Time.deltaTime;
                if (footstepTimer <= 0f)
                {
                    movementAudio.PlayOneShot(isRunning ? runStepClip : walkStepClip, isRunning ? 1f : 0.72f);
                    footstepTimer = grinnerSoundClip != null ? (isRunning ? 0.85f : 1.45f) : (isRunning ? 0.34f : 0.72f);
                }
            }
        }
        AnimateMonster(Time.deltaTime);
    }

    private Light FindFlashlightOnMonster()
    {
        Light[] lights = FindObjectsOfType<Light>(true);
        NetworkApe local = NetworkApe.Local;
        for (int i = 0; i < lights.Length; i++)
        {
            Light candidate = lights[i];
            if (candidate == null || !candidate.enabled || !candidate.gameObject.activeInHierarchy ||
                candidate.type != LightType.Spot || candidate.intensity <= 0.05f) continue;

            bool belongsToPlayer = candidate.transform.IsChildOf(player);
            if (local != null)
            {
                if (local.head != null && candidate.transform.IsChildOf(local.head)) belongsToPlayer = true;
                if (local.leftHand != null && candidate.transform.IsChildOf(local.leftHand)) belongsToPlayer = true;
                if (local.rightHand != null && candidate.transform.IsChildOf(local.rightHand)) belongsToPlayer = true;
            }
            if (!belongsToPlayer) continue;

            Vector3 target = transform.position + Vector3.up * 0.9f;
            Vector3 toMonster = target - candidate.transform.position;
            float distance = toMonster.magnitude;
            if (distance > candidate.range || distance < 0.1f) continue;
            if (Vector3.Angle(candidate.transform.forward, toMonster) > candidate.spotAngle * 0.55f) continue;

            RaycastHit hit;
            if (Physics.Raycast(candidate.transform.position, toMonster.normalized, out hit, distance))
            {
                if (!hit.transform.IsChildOf(transform)) continue;
            }
            return candidate;
        }
        return null;
    }

    private void ChooseFleeCell(Vector3 lightPosition)
    {
        fleeTargetCell = currentCell;
        float bestDistance = -1f;
        int[] dx = { 0, 1, 0, -1 };
        int[] dz = { 1, 0, -1, 0 };
        int[,] depth = new int[MazeSize, MazeSize];
        bool[,] visited = new bool[MazeSize, MazeSize];
        var queue = new System.Collections.Generic.Queue<Vector2Int>();
        queue.Enqueue(currentCell);
        visited[currentCell.x, currentCell.y] = true;

        // Search up to five connected passages so the Mimic has room to retreat.
        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            int steps = depth[cell.x, cell.y];
            if (steps >= 2)
            {
                float distance = (CellCenter(cell) - lightPosition).sqrMagnitude;
                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    fleeTargetCell = cell;
                }
            }
            if (steps >= 5) continue;

            for (int direction = 0; direction < 4; direction++)
            {
                int nx = cell.x + dx[direction];
                int nz = cell.y + dz[direction];
                if (nx < 0 || nx >= MazeSize || nz < 0 || nz >= MazeSize ||
                    visited[nx, nz] || !passages[cell.x, cell.y, direction]) continue;
                visited[nx, nz] = true;
                depth[nx, nz] = steps + 1;
                queue.Enqueue(new Vector2Int(nx, nz));
            }
        }
    }

    private void KillLocalPlayer()
    {
        NetworkApe victim = NetworkApe.Local;
        if (victim == null || victim.Object == null || !victim.Object.IsValid) return;

        killedLocalPlayer = true;
        Debug.Log("[Gilla Mimic] The Mimic caught the local player. Broadcasting stolen identity.");
        victim.RPC_MimicStoleIdentity(victim.PlayerId, transform.position);
        if (distortionClip != null)
            movementAudio.PlayOneShot(distortionClip, 1f);
        StartCoroutine(CloseGameAfterDeath());
    }

    private System.Collections.IEnumerator CloseGameAfterDeath()
    {
        yield return new WaitForSeconds(2.5f);
        // Cleanly leave the game after the death beat; this is not a crash.
        Application.Quit();
    }

    public static void ApplyStolenIdentity(int playerId, Vector3 mimicPosition)
    {
        GillaAnalogBroadcastMonster[] monsters = FindObjectsOfType<GillaAnalogBroadcastMonster>(true);
        for (int i = 0; i < monsters.Length; i++)
        {
            if (monsters[i] != null)
                monsters[i].AdoptIdentity(playerId, mimicPosition);
        }
    }

    private void AdoptIdentity(int playerId, Vector3 mimicPosition)
    {
        NetworkApe victim = null;
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe candidate = NetworkApe.All[i];
            if (candidate != null && candidate.PlayerId == playerId)
            {
                victim = candidate;
                break;
            }
        }
        if (victim == null || victim.ape == null) return;

        if (stolenVisual != null) Destroy(stolenVisual.gameObject);
        if (stolenNameLabel != null) Destroy(stolenNameLabel.gameObject);
        if (baseMonsterVisual != null) baseMonsterVisual.gameObject.SetActive(false);

        GameObject copy = Instantiate(victim.ape, transform);
        copy.name = "Mimic Stolen Identity - " + victim.PlayerName;
        stolenVisual = copy.transform;
        stolenVisual.localPosition = Vector3.zero;
        stolenVisual.localRotation = Quaternion.identity;
        stolenVisual.localScale = victim.ape.transform.localScale;
        stolenVisual.gameObject.SetActive(true);

        foreach (MonoBehaviour behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
        foreach (AudioSource source in copy.GetComponentsInChildren<AudioSource>(true))
            source.enabled = false;
        foreach (Rigidbody body in copy.GetComponentsInChildren<Rigidbody>(true))
        {
            body.isKinematic = true;
            body.detectCollisions = false;
        }

        GameObject labelObject = new GameObject("Mimic Stolen Player Name");
        labelObject.transform.SetParent(stolenVisual, false);
        labelObject.transform.localPosition = Vector3.up * 2.1f;
        stolenNameLabel = labelObject.AddComponent<TextMesh>();
        stolenNameLabel.text = string.IsNullOrEmpty(victim.PlayerName) ? "UNKNOWN" : victim.PlayerName;
        stolenNameLabel.anchor = TextAnchor.MiddleCenter;
        stolenNameLabel.alignment = TextAlignment.Center;
        stolenNameLabel.characterSize = 0.12f;
        stolenNameLabel.fontSize = 48;
        stolenNameLabel.color = victim.FurColour;

        transform.position = mimicPosition;
        GillaMimicVoiceCapture.PlayForPlayer(playerId, mimicPosition);
        Debug.Log("[Gilla Mimic] Adopted player identity: " + victim.PlayerName);
    }

    private void RebuildRoute()
    {
        if (player == null) return;

        Vector2Int target = fleeing ? fleeTargetCell : entranceCell;
        Vector3 playerOffset = player.position - mazeOrigin;
        float entranceDepth = (entranceCell.y + 0.5f) * CellSize;
        if (!fleeing && playerOffset.x >= 0f && playerOffset.z >= entranceDepth &&
            playerOffset.x < MazeSize * CellSize && playerOffset.z < MazeSize * CellSize)
        {
            target = new Vector2Int(
                Mathf.Clamp(Mathf.FloorToInt(playerOffset.x / CellSize), 0, MazeSize - 1),
                Mathf.Clamp(Mathf.FloorToInt(playerOffset.z / CellSize), 0, MazeSize - 1));
        }

        Vector2Int nearest = currentCell;
        Vector3 currentCenter = CellCenter(currentCell);
        Vector3 offset = transform.position - currentCenter;
        if (offset.magnitude > 2.2f)
            nearest = currentCell;

        var queue = new System.Collections.Generic.Queue<Vector2Int>();
        var visited = new bool[MazeSize, MazeSize];
        var previous = new Vector2Int[MazeSize, MazeSize];
        queue.Enqueue(nearest);
        visited[nearest.x, nearest.y] = true;
        int[] dx = { 0, 1, 0, -1 };
        int[] dz = { 1, 0, -1, 0 };

        while (queue.Count > 0)
        {
            Vector2Int cell = queue.Dequeue();
            if (cell == target) break;
            for (int direction = 0; direction < 4; direction++)
            {
                int nx = cell.x + dx[direction];
                int nz = cell.y + dz[direction];
                if (nx < 0 || nx >= MazeSize || nz < 0 || nz >= MazeSize ||
                    visited[nx, nz] || !passages[cell.x, cell.y, direction]) continue;
                visited[nx, nz] = true;
                previous[nx, nz] = cell;
                queue.Enqueue(new Vector2Int(nx, nz));
            }
        }

        route.Clear();
        routeIndex = 1;
        if (!visited[target.x, target.y]) return;
        var reverse = new System.Collections.Generic.List<Vector2Int>();
        Vector2Int cursor = target;
        reverse.Add(cursor);
        while (cursor != nearest)
        {
            cursor = previous[cursor.x, cursor.y];
            reverse.Add(cursor);
        }
        reverse.Reverse();
        route.AddRange(reverse);
        if (route.Count > 0) currentCell = route[0];
    }

    private AudioClip CreateFootstepClip(string clipName, float frequency, float duration)
    {
        const int sampleRate = 22050;
        int count = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[count];
        uint seed = (uint)clipName.GetHashCode();
        for (int i = 0; i < count; i++)
        {
            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed >> 8) / 8388607.5f) - 1f;
            float t = i / (float)sampleRate;
            float envelope = Mathf.Exp(-t * 17f) * Mathf.Clamp01(t * 90f);
            float thump = Mathf.Sin(2f * Mathf.PI * frequency * t) * Mathf.Exp(-t * 23f);
            samples[i] = (noise * 0.42f + thump * 0.85f) * envelope * 0.8f;
        }
        var clip = AudioClip.Create(clipName, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateBroadcastAmbience()
    {
        const int sampleRate = 22050;
        const int count = sampleRate * 4;
        float[] samples = new float[count];
        uint seed = 0xA51C39u;
        float slowWave = 0f;
        for (int i = 0; i < count; i++)
        {
            seed = seed * 1103515245u + 12345u;
            float noise = ((seed >> 8) / 8388607.5f) - 1f;
            float t = i / (float)sampleRate;
            float breath = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.22f * t));
            slowWave = slowWave * 0.995f + noise * 0.005f;
            samples[i] = (noise * 0.12f + slowWave * 2.8f) * breath * 0.42f;
        }
        var clip = AudioClip.Create("Faint Broadcast Breathing And Static", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateSignalBurst()
    {
        const int sampleRate = 22050;
        const int count = sampleRate / 2;
        float[] samples = new float[count];
        uint seed = 0xD15EA5Eu;
        for (int i = 0; i < count; i++)
        {
            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed >> 8) / 8388607.5f) - 1f;
            float t = i / (float)sampleRate;
            float envelope = Mathf.Pow(1f - t / 0.5f, 1.8f);
            float carrier = Mathf.Sin(2f * Mathf.PI * (95f + 38f * Mathf.Sin(t * 47f)) * t);
            samples[i] = (noise * 0.72f + carrier * 0.28f) * envelope * 0.75f;
        }
        var clip = AudioClip.Create("Close Range Radio Distortion", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
