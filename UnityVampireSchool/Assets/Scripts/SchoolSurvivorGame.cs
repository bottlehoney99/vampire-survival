using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public enum SchoolSkillType
{
    ChalkOrbit,
    NotebookStorm,
    TrayGuard,
    BellWave
}

public sealed class SchoolSurvivorGame : MonoBehaviour
{
    public static SchoolSurvivorGame Instance { get; private set; }

    const float ArenaRadius = 17.5f;
    const int MaxSkillLevel = 5;

    readonly List<SchoolZombie> enemies = new List<SchoolZombie>();
    readonly List<ExpShard> pickups = new List<ExpShard>();
    readonly Dictionary<SchoolSkillType, int> skillLevels = new Dictionary<SchoolSkillType, int>();
    readonly List<Transform> chalkOrbiters = new List<Transform>();

    readonly SkillDefinition[] skillDefinitions =
    {
        new SkillDefinition(SchoolSkillType.ChalkOrbit, "Chalk Orbit", "Spinning chalks grind down nearby zombies."),
        new SkillDefinition(SchoolSkillType.NotebookStorm, "Notebook Storm", "Magic pages fly toward the closest zombie."),
        new SkillDefinition(SchoolSkillType.TrayGuard, "Tray Guard", "A cafeteria tray slam knocks enemies away."),
        new SkillDefinition(SchoolSkillType.BellWave, "Bell Wave", "A school bell shockwave clears the hallway.")
    };

    Transform player;
    PlayerMover playerMover;
    Camera mainCamera;

    Sprite backgroundSprite;
    Sprite playerSprite;
    Sprite zombieSprite;
    Sprite chalkSprite;
    Sprite notebookSprite;
    Sprite traySprite;
    Sprite bellSprite;

    Text timerText;
    Text killText;
    Text levelText;
    Text hpText;
    Text gameOverText;
    Image hpFill;
    Image xpFill;
    Image[] skillImages;
    Text[] skillTexts;
    GameObject levelPanel;
    Transform levelChoiceRoot;

    float elapsed;
    float spawnTimer;
    float notebookTimer;
    float trayTimer;
    float bellTimer;
    int level = 1;
    int xp;
    int kills;
    bool gameOver;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindObjectOfType<SchoolSurvivorGame>() != null)
            return;

        GameObject host = new GameObject("Vampire School Survivor Runtime");
        host.AddComponent<SchoolSurvivorGame>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        Time.timeScale = 1f;
        LoadGeneratedArt();
        BuildWorld();
        BuildHud();
        SetSkillLevel(SchoolSkillType.ChalkOrbit, 1);
    }

    void Update()
    {
        if (gameOver)
        {
            if (Input.GetKeyDown(KeyCode.R))
                Restart();
            return;
        }

        elapsed += Time.deltaTime;
        SpawnLoop();
        SkillLoop();
        UpdateChalkOrbiters();
        UpdateHud();
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            Time.timeScale = 1f;
        }
    }

    void LoadGeneratedArt()
    {
        backgroundSprite = LoadSprite("school_background", 100f);
        playerSprite = LoadSprite("player", 512f);
        zombieSprite = LoadSprite("zombie", 512f);
        chalkSprite = LoadSprite("skill_chalk", 512f);
        notebookSprite = LoadSprite("skill_notebook", 512f);
        traySprite = LoadSprite("skill_tray", 512f);
        bellSprite = LoadSprite("skill_bell", 512f);
    }

    Sprite LoadSprite(string resourceName, float pixelsPerUnit)
    {
        string path = "Sprites/" + resourceName;
        Sprite importedSprite = Resources.Load<Sprite>(path);
        if (importedSprite != null)
            return importedSprite;

        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture == null)
        {
            Debug.LogError("Missing generated sprite: " + path);
            return null;
        }

        return Sprite.Create(
            texture,
            new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit);
    }

    void BuildWorld()
    {
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.transform.SetParent(transform, false);
        mainCamera = cameraObject.AddComponent<Camera>();
        mainCamera.tag = "MainCamera";
        mainCamera.orthographic = true;
        mainCamera.orthographicSize = 7.2f;
        mainCamera.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        cameraObject.AddComponent<AudioListener>();

        GameObject background = new GameObject("Generated High School Background");
        background.transform.SetParent(transform, false);
        SpriteRenderer backgroundRenderer = background.AddComponent<SpriteRenderer>();
        backgroundRenderer.sprite = backgroundSprite;
        backgroundRenderer.sortingOrder = -100;
        if (backgroundSprite != null)
        {
            float maxSize = Mathf.Max(backgroundSprite.bounds.size.x, backgroundSprite.bounds.size.y);
            float scale = (ArenaRadius * 2.25f) / Mathf.Max(0.01f, maxSize);
            background.transform.localScale = Vector3.one * scale;
        }

        GameObject playerObject = CreateSpriteObject("Student Protagonist", playerSprite, 20, Vector3.zero, 1.05f);
        player = playerObject.transform;
        playerMover = playerObject.AddComponent<PlayerMover>();
        playerMover.Init(ArenaRadius);
        cameraObject.AddComponent<CameraFollow>().Init(player);
    }

    GameObject CreateSpriteObject(string objectName, Sprite sprite, int sortingOrder, Vector3 position, float scale)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(transform, false);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = sortingOrder;
        return go;
    }

    void BuildHud()
    {
        GameObject canvasObject = new GameObject("Survivor HUD");
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        canvasObject.AddComponent<GraphicRaycaster>();

        GameObject topBar = CreatePanel("Top Bar", canvasObject.transform, new Color(0.03f, 0.035f, 0.055f, 0.82f));
        RectTransform topRect = topBar.GetComponent<RectTransform>();
        topRect.anchorMin = new Vector2(0f, 1f);
        topRect.anchorMax = new Vector2(1f, 1f);
        topRect.pivot = new Vector2(0.5f, 1f);
        topRect.sizeDelta = new Vector2(0f, 74f);
        topRect.anchoredPosition = Vector2.zero;

        timerText = CreateText("Timer", topBar.transform, "00:00", 28, TextAnchor.MiddleLeft);
        SetRect(timerText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(170f, -4f), new Vector2(170f, 0f));
        killText = CreateText("Kills", topBar.transform, "KILLS 0", 22, TextAnchor.MiddleLeft);
        SetRect(killText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(330f, -6f), new Vector2(190f, 0f));
        levelText = CreateText("Level", topBar.transform, "LV 1", 22, TextAnchor.MiddleLeft);
        SetRect(levelText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(520f, -6f), new Vector2(130f, 0f));
        hpText = CreateText("HP Text", topBar.transform, "HP", 20, TextAnchor.MiddleRight);
        SetRect(hpText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-470f, -4f), new Vector2(80f, 0f));

        Image hpBack = CreateBar("HP Back", topBar.transform, new Color(0.12f, 0.12f, 0.16f, 1f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-260f, 12f), new Vector2(360f, 18f));
        hpFill = CreateBar("HP Fill", hpBack.transform, new Color(0.98f, 0.18f, 0.28f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        hpFill.type = Image.Type.Filled;
        hpFill.fillMethod = Image.FillMethod.Horizontal;

        Image xpBack = CreateBar("XP Back", canvasObject.transform, new Color(0.05f, 0.06f, 0.08f, 0.95f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 16f));
        xpFill = CreateBar("XP Fill", xpBack.transform, new Color(0.08f, 0.75f, 1f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        xpFill.type = Image.Type.Filled;
        xpFill.fillMethod = Image.FillMethod.Horizontal;

        BuildSkillBar(canvasObject.transform);
        BuildLevelPanel(canvasObject.transform);
        BuildGameOverText(canvasObject.transform);
    }

    void BuildSkillBar(Transform parent)
    {
        GameObject bar = CreatePanel("Skill Bar", parent, new Color(0.03f, 0.035f, 0.055f, 0.72f));
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0.5f, 0f);
        barRect.anchorMax = new Vector2(0.5f, 0f);
        barRect.pivot = new Vector2(0.5f, 0f);
        barRect.sizeDelta = new Vector2(560f, 86f);
        barRect.anchoredPosition = new Vector2(0f, 26f);

        skillImages = new Image[skillDefinitions.Length];
        skillTexts = new Text[skillDefinitions.Length];
        for (int i = 0; i < skillDefinitions.Length; i++)
        {
            GameObject slot = CreatePanel("Skill Slot " + i, bar.transform, new Color(0.10f, 0.11f, 0.16f, 0.95f));
            RectTransform slotRect = slot.GetComponent<RectTransform>();
            slotRect.anchorMin = new Vector2(0f, 0.5f);
            slotRect.anchorMax = new Vector2(0f, 0.5f);
            slotRect.pivot = new Vector2(0f, 0.5f);
            slotRect.sizeDelta = new Vector2(118f, 62f);
            slotRect.anchoredPosition = new Vector2(18f + i * 132f, 0f);

            Image icon = CreateImage("Icon", slot.transform, GetSkillSprite(skillDefinitions[i].Type));
            SetRect(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(46f, 46f));
            skillImages[i] = icon;

            Text text = CreateText("Level", slot.transform, "LV 0", 16, TextAnchor.MiddleLeft);
            SetRect(text.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(62f, 0f), new Vector2(-66f, 0f));
            skillTexts[i] = text;
        }
    }

    void BuildLevelPanel(Transform parent)
    {
        levelPanel = CreatePanel("Level Up Panel", parent, new Color(0f, 0f, 0f, 0.72f));
        RectTransform panelRect = levelPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        Text title = CreateText("Title", levelPanel.transform, "LEVEL UP", 42, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 156f), new Vector2(520f, 72f));

        GameObject choiceRootObject = new GameObject("Choices", typeof(RectTransform));
        choiceRootObject.transform.SetParent(levelPanel.transform, false);
        levelChoiceRoot = choiceRootObject.transform;
        SetRect((RectTransform)levelChoiceRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -16f), new Vector2(920f, 240f));

        levelPanel.SetActive(false);
    }

    void BuildGameOverText(Transform parent)
    {
        gameOverText = CreateText("Game Over", parent, "", 38, TextAnchor.MiddleCenter);
        gameOverText.color = new Color(1f, 0.9f, 0.45f, 1f);
        SetRect(gameOverText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 180f));
        gameOverText.gameObject.SetActive(false);
    }

    GameObject CreatePanel(string objectName, Transform parent, Color color)
    {
        GameObject panel = new GameObject(objectName, typeof(RectTransform));
        panel.transform.SetParent(parent, false);
        Image image = panel.AddComponent<Image>();
        image.color = color;
        return panel;
    }

    Image CreateImage(string objectName, Transform parent, Sprite sprite)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.color = Color.white;
        return image;
    }

    Image CreateBar(string objectName, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = color;
        SetRect(image.rectTransform, anchorMin, anchorMax, position, size);
        return image;
    }

    Text CreateText(string objectName, Transform parent, string text, int size, TextAnchor alignment)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Text label = go.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.text = text;
        label.fontSize = size;
        label.alignment = alignment;
        label.color = Color.white;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    void SpawnLoop()
    {
        if (player == null || Time.timeScale <= 0f)
            return;

        float interval = Mathf.Lerp(1.15f, 0.28f, Mathf.Clamp01(elapsed / 280f));
        spawnTimer += Time.deltaTime;
        if (spawnTimer < interval)
            return;

        spawnTimer = 0f;
        int count = 1 + Mathf.FloorToInt(elapsed / 55f);
        for (int i = 0; i < count; i++)
            SpawnZombie();
    }

    void SpawnZombie()
    {
        Vector2 center = player.position;
        Vector2 direction = Random.insideUnitCircle.normalized;
        if (direction.sqrMagnitude < 0.01f)
            direction = Vector2.right;

        float distance = Random.Range(10.5f, 13.5f);
        Vector2 spawn = center + direction * distance;
        spawn = Vector2.ClampMagnitude(spawn, ArenaRadius - 0.7f);

        GameObject zombieObject = CreateSpriteObject("Uniform Zombie", zombieSprite, 10, spawn, Random.Range(0.9f, 1.12f));
        SchoolZombie zombie = zombieObject.AddComponent<SchoolZombie>();
        zombie.Init(this, player, elapsed);
        enemies.Add(zombie);
    }

    void SkillLoop()
    {
        if (player == null || Time.timeScale <= 0f)
            return;

        int notebookLevel = GetSkillLevel(SchoolSkillType.NotebookStorm);
        if (notebookLevel > 0)
        {
            notebookTimer -= Time.deltaTime;
            if (notebookTimer <= 0f)
            {
                notebookTimer = Mathf.Max(0.22f, 0.92f - notebookLevel * 0.08f);
                FireNotebookStorm(notebookLevel);
            }
        }

        int trayLevel = GetSkillLevel(SchoolSkillType.TrayGuard);
        if (trayLevel > 0)
        {
            trayTimer -= Time.deltaTime;
            if (trayTimer <= 0f)
            {
                trayTimer = Mathf.Max(1.35f, 3.4f - trayLevel * 0.22f);
                SpawnPulse("Tray Guard", traySprite, player.position, true, 1.8f + trayLevel * 0.22f, 0.58f, 13f + trayLevel * 4.5f, 1.1f, SchoolSkillType.TrayGuard);
            }
        }

        int bellLevel = GetSkillLevel(SchoolSkillType.BellWave);
        if (bellLevel > 0)
        {
            bellTimer -= Time.deltaTime;
            if (bellTimer <= 0f)
            {
                bellTimer = Mathf.Max(2.0f, 4.5f - bellLevel * 0.28f);
                SpawnPulse("Bell Wave", bellSprite, player.position, false, 3.4f + bellLevel * 0.46f, 0.86f, 10f + bellLevel * 4f, 0.8f, SchoolSkillType.BellWave);
            }
        }
    }

    void UpdateChalkOrbiters()
    {
        int levelValue = GetSkillLevel(SchoolSkillType.ChalkOrbit);
        int desired = levelValue <= 0 ? 0 : Mathf.Min(7, levelValue + 2);
        while (chalkOrbiters.Count < desired)
        {
            GameObject orb = CreateSpriteObject("Generated Chalk Orbiter", chalkSprite, 18, player.position, 0.42f);
            chalkOrbiters.Add(orb.transform);
        }

        while (chalkOrbiters.Count > desired)
        {
            Transform last = chalkOrbiters[chalkOrbiters.Count - 1];
            chalkOrbiters.RemoveAt(chalkOrbiters.Count - 1);
            if (last != null)
                Destroy(last.gameObject);
        }

        if (player == null || desired == 0)
            return;

        float radius = 1.08f + levelValue * 0.14f;
        float speed = 120f + levelValue * 18f;
        for (int i = 0; i < chalkOrbiters.Count; i++)
        {
            Transform orb = chalkOrbiters[i];
            if (orb == null)
                continue;

            float angle = (Time.time * speed + i * (360f / desired)) * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
            orb.position = player.position + offset;
            orb.Rotate(0f, 0f, 220f * Time.deltaTime);
        }

        float damage = 5f + levelValue * 2.4f;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            SchoolZombie enemy = enemies[i];
            if (enemy == null)
                continue;

            for (int j = 0; j < chalkOrbiters.Count; j++)
            {
                Transform orb = chalkOrbiters[j];
                if (orb == null)
                    continue;

                if (Vector2.Distance(orb.position, enemy.transform.position) < 0.55f && enemy.TryTimedHit(SchoolSkillType.ChalkOrbit, 0.2f))
                {
                    Vector2 push = ((Vector2)enemy.transform.position - (Vector2)player.position).normalized * 0.16f;
                    enemy.TakeDamage(damage, push);
                }
            }
        }
    }

    void FireNotebookStorm(int skillLevel)
    {
        SchoolZombie target = FindNearestEnemy(player.position, 10f);
        if (target == null)
            return;

        int shots = 1 + Mathf.FloorToInt(skillLevel / 2f);
        Vector2 baseDirection = ((Vector2)target.transform.position - (Vector2)player.position).normalized;
        if (baseDirection.sqrMagnitude < 0.01f)
            baseDirection = Vector2.up;

        for (int i = 0; i < shots; i++)
        {
            float spread = shots == 1 ? 0f : Mathf.Lerp(-15f, 15f, i / (float)(shots - 1));
            Vector2 direction = Quaternion.Euler(0f, 0f, spread) * baseDirection;
            GameObject projectileObject = CreateSpriteObject("Notebook Page Projectile", notebookSprite, 16, player.position + (Vector3)(direction * 0.7f), 0.32f);
            SchoolProjectile projectile = projectileObject.AddComponent<SchoolProjectile>();
            projectile.Init(this, direction, 8.6f + skillLevel * 0.35f, 10f + skillLevel * 3.2f, 1 + skillLevel / 3, 2.7f);
        }
    }

    void SpawnPulse(string name, Sprite sprite, Vector2 origin, bool followPlayer, float radius, float duration, float damage, float knockback, SchoolSkillType type)
    {
        GameObject pulseObject = CreateSpriteObject(name, sprite, 15, origin, 0.1f);
        SkillPulse pulse = pulseObject.AddComponent<SkillPulse>();
        pulse.Init(this, player, followPlayer, radius, duration, damage, knockback, type);
    }

    SchoolZombie FindNearestEnemy(Vector2 origin, float maxDistance)
    {
        SchoolZombie best = null;
        float bestDistance = maxDistance * maxDistance;
        for (int i = 0; i < enemies.Count; i++)
        {
            SchoolZombie enemy = enemies[i];
            if (enemy == null)
                continue;

            float distance = ((Vector2)enemy.transform.position - origin).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = enemy;
            }
        }

        return best;
    }

    public IReadOnlyList<SchoolZombie> Enemies
    {
        get { return enemies; }
    }

    public Transform Player
    {
        get { return player; }
    }

    public void RemoveEnemy(SchoolZombie enemy)
    {
        enemies.Remove(enemy);
    }

    public void RegisterPickup(ExpShard pickup)
    {
        pickups.Add(pickup);
    }

    public void RemovePickup(ExpShard pickup)
    {
        pickups.Remove(pickup);
    }

    public void ZombieKilled(Vector2 position, int xpValue)
    {
        kills++;
        GameObject shardObject = CreateSpriteObject("XP Chalk Shard", chalkSprite, 12, position, 0.22f);
        ExpShard shard = shardObject.AddComponent<ExpShard>();
        shard.Init(this, player, xpValue);
        RegisterPickup(shard);
    }

    public void GainXp(int amount)
    {
        xp += amount;
        int needed = XpNeeded();
        if (xp < needed)
            return;

        xp -= needed;
        level++;
        ShowLevelChoices();
    }

    int XpNeeded()
    {
        return 12 + level * 8;
    }

    void ShowLevelChoices()
    {
        if (levelPanel == null)
            return;

        for (int i = levelChoiceRoot.childCount - 1; i >= 0; i--)
            Destroy(levelChoiceRoot.GetChild(i).gameObject);

        List<SkillDefinition> options = new List<SkillDefinition>();
        for (int i = 0; i < skillDefinitions.Length; i++)
        {
            if (GetSkillLevel(skillDefinitions[i].Type) < MaxSkillLevel)
                options.Add(skillDefinitions[i]);
        }

        if (options.Count == 0)
            return;

        levelPanel.SetActive(true);
        Time.timeScale = 0f;

        for (int i = 0; i < options.Count; i++)
        {
            SkillDefinition option = options[i];
            GameObject card = CreatePanel("Choice " + option.Name, levelChoiceRoot, new Color(0.08f, 0.09f, 0.14f, 0.98f));
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0f, 0.5f);
            cardRect.anchorMax = new Vector2(0f, 0.5f);
            cardRect.pivot = new Vector2(0f, 0.5f);
            cardRect.sizeDelta = new Vector2(210f, 218f);
            cardRect.anchoredPosition = new Vector2(8f + i * 228f, 0f);

            Button button = card.AddComponent<Button>();
            button.targetGraphic = card.GetComponent<Image>();
            SchoolSkillType selectedType = option.Type;
            button.onClick.AddListener(delegate { ChooseSkill(selectedType); });

            Image icon = CreateImage("Icon", card.transform, GetSkillSprite(option.Type));
            SetRect(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(74f, 74f));

            int nextLevel = GetSkillLevel(option.Type) + 1;
            Text name = CreateText("Name", card.transform, option.Name + "\nLV " + nextLevel, 22, TextAnchor.MiddleCenter);
            SetRect(name.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -124f), new Vector2(-24f, 54f));

            Text description = CreateText("Description", card.transform, option.Description, 15, TextAnchor.UpperCenter);
            description.color = new Color(0.84f, 0.88f, 1f, 1f);
            SetRect(description.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 48f), new Vector2(-24f, 62f));
        }
    }

    void ChooseSkill(SchoolSkillType type)
    {
        SetSkillLevel(type, GetSkillLevel(type) + 1);
        levelPanel.SetActive(false);
        Time.timeScale = 1f;
        UpdateHud();
    }

    void SetSkillLevel(SchoolSkillType type, int value)
    {
        skillLevels[type] = Mathf.Clamp(value, 0, MaxSkillLevel);
        if (type == SchoolSkillType.NotebookStorm && notebookTimer <= 0f)
            notebookTimer = 0.2f;
        if (type == SchoolSkillType.TrayGuard && trayTimer <= 0f)
            trayTimer = 0.35f;
        if (type == SchoolSkillType.BellWave && bellTimer <= 0f)
            bellTimer = 0.55f;
        UpdateHud();
    }

    int GetSkillLevel(SchoolSkillType type)
    {
        int result;
        return skillLevels.TryGetValue(type, out result) ? result : 0;
    }

    Sprite GetSkillSprite(SchoolSkillType type)
    {
        switch (type)
        {
            case SchoolSkillType.ChalkOrbit:
                return chalkSprite;
            case SchoolSkillType.NotebookStorm:
                return notebookSprite;
            case SchoolSkillType.TrayGuard:
                return traySprite;
            case SchoolSkillType.BellWave:
                return bellSprite;
            default:
                return chalkSprite;
        }
    }

    void UpdateHud()
    {
        if (timerText == null || playerMover == null)
            return;

        int minutes = Mathf.FloorToInt(elapsed / 60f);
        int seconds = Mathf.FloorToInt(elapsed % 60f);
        timerText.text = minutes.ToString("00") + ":" + seconds.ToString("00");
        killText.text = "KILLS " + kills;
        levelText.text = "LV " + level;
        hpText.text = "HP " + Mathf.CeilToInt(playerMover.Health) + "/" + Mathf.CeilToInt(playerMover.MaxHealth);
        hpFill.fillAmount = Mathf.Clamp01(playerMover.Health / playerMover.MaxHealth);
        xpFill.fillAmount = Mathf.Clamp01(xp / (float)XpNeeded());

        for (int i = 0; i < skillDefinitions.Length; i++)
        {
            int skillLevel = GetSkillLevel(skillDefinitions[i].Type);
            skillTexts[i].text = "LV " + skillLevel;
            skillImages[i].color = skillLevel > 0 ? Color.white : new Color(0.55f, 0.58f, 0.66f, 0.75f);
        }
    }

    public void PlayerDied()
    {
        if (gameOver)
            return;

        gameOver = true;
        Time.timeScale = 0f;
        gameOverText.text = "GAME OVER\nSurvived " + Mathf.FloorToInt(elapsed) + "s  |  Kills " + kills + "\nPress R to restart";
        gameOverText.gameObject.SetActive(true);
    }

    void Restart()
    {
        Time.timeScale = 1f;
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);

        enemies.Clear();
        pickups.Clear();
        skillLevels.Clear();
        chalkOrbiters.Clear();

        player = null;
        playerMover = null;
        mainCamera = null;
        timerText = null;
        killText = null;
        levelText = null;
        hpText = null;
        hpFill = null;
        xpFill = null;
        skillImages = null;
        skillTexts = null;
        levelPanel = null;
        levelChoiceRoot = null;
        gameOverText = null;

        elapsed = 0f;
        spawnTimer = 0f;
        notebookTimer = 0f;
        trayTimer = 0f;
        bellTimer = 0f;
        level = 1;
        xp = 0;
        kills = 0;
        gameOver = false;

        BuildWorld();
        BuildHud();
        SetSkillLevel(SchoolSkillType.ChalkOrbit, 1);
    }

    sealed class SkillDefinition
    {
        public readonly SchoolSkillType Type;
        public readonly string Name;
        public readonly string Description;

        public SkillDefinition(SchoolSkillType type, string name, string description)
        {
            Type = type;
            Name = name;
            Description = description;
        }
    }
}

public sealed class PlayerMover : MonoBehaviour
{
    float arenaRadius;
    float invulnerableUntil;

    public float MaxHealth { get; private set; }
    public float Health { get; private set; }

    public void Init(float arena)
    {
        arenaRadius = arena;
        MaxHealth = 100f;
        Health = MaxHealth;
    }

    void Update()
    {
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (input.sqrMagnitude > 1f)
            input.Normalize();

        float speed = 4.25f;
        Vector3 next = transform.position + (Vector3)(input * speed * Time.deltaTime);
        Vector2 clamped = Vector2.ClampMagnitude(new Vector2(next.x, next.y), arenaRadius - 0.6f);
        transform.position = new Vector3(clamped.x, clamped.y, 0f);
    }

    public void TakeDamage(float amount)
    {
        if (Time.time < invulnerableUntil)
            return;

        invulnerableUntil = Time.time + 0.45f;
        Health = Mathf.Max(0f, Health - amount);
        if (Health <= 0f && SchoolSurvivorGame.Instance != null)
            SchoolSurvivorGame.Instance.PlayerDied();
    }
}

public sealed class CameraFollow : MonoBehaviour
{
    Transform target;
    Vector3 velocity;

    public void Init(Transform followTarget)
    {
        target = followTarget;
    }

    void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 wanted = new Vector3(target.position.x, target.position.y, -10f);
        transform.position = Vector3.SmoothDamp(transform.position, wanted, ref velocity, 0.12f);
    }
}

public sealed class SchoolZombie : MonoBehaviour
{
    readonly float[] nextHitTimes = new float[4];

    SchoolSurvivorGame runtime;
    Transform player;
    SpriteRenderer spriteRenderer;
    float health;
    float speed;
    float damage;
    float attackTimer;
    float flashUntil;
    int xpValue;
    bool dying;

    public void Init(SchoolSurvivorGame game, Transform target, float elapsed)
    {
        runtime = game;
        player = target;
        spriteRenderer = GetComponent<SpriteRenderer>();
        health = 18f + elapsed * 0.13f;
        speed = Random.Range(1.15f, 1.85f) + elapsed * 0.0025f;
        damage = 8f + elapsed * 0.01f;
        xpValue = 4 + Mathf.FloorToInt(elapsed / 70f);
    }

    void Update()
    {
        if (dying || player == null)
            return;

        Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
        float distance = toPlayer.magnitude;
        if (distance > 0.05f)
        {
            Vector2 direction = toPlayer / distance;
            transform.position += (Vector3)(direction * speed * Time.deltaTime);
            if (direction.x != 0f)
                transform.localScale = new Vector3(Mathf.Sign(direction.x) * Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        }

        attackTimer -= Time.deltaTime;
        if (distance < 0.78f && attackTimer <= 0f)
        {
            attackTimer = 0.62f;
            PlayerMover playerMover = player.GetComponent<PlayerMover>();
            if (playerMover != null)
                playerMover.TakeDamage(damage);
        }

        if (spriteRenderer != null)
            spriteRenderer.color = Time.time < flashUntil ? new Color(1f, 0.45f, 0.45f) : Color.white;
    }

    public bool TryTimedHit(SchoolSkillType type, float interval)
    {
        int index = (int)type;
        if (Time.time < nextHitTimes[index])
            return false;

        nextHitTimes[index] = Time.time + interval;
        return true;
    }

    public void TakeDamage(float amount, Vector2 knockback)
    {
        if (dying)
            return;

        health -= amount;
        flashUntil = Time.time + 0.08f;
        transform.position += (Vector3)knockback;
        if (health <= 0f)
            Die();
    }

    void Die()
    {
        dying = true;
        if (runtime != null)
        {
            runtime.RemoveEnemy(this);
            runtime.ZombieKilled(transform.position, xpValue);
        }

        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (!dying && runtime != null)
            runtime.RemoveEnemy(this);
    }
}

public sealed class SchoolProjectile : MonoBehaviour
{
    readonly HashSet<SchoolZombie> hitEnemies = new HashSet<SchoolZombie>();

    SchoolSurvivorGame runtime;
    Vector2 direction;
    float speed;
    float damage;
    float life;
    int pierce;

    public void Init(SchoolSurvivorGame game, Vector2 moveDirection, float projectileSpeed, float projectileDamage, int projectilePierce, float lifetime)
    {
        runtime = game;
        direction = moveDirection.normalized;
        speed = projectileSpeed;
        damage = projectileDamage;
        pierce = projectilePierce;
        life = lifetime;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle - 20f);
    }

    void Update()
    {
        transform.position += (Vector3)(direction * speed * Time.deltaTime);
        transform.Rotate(0f, 0f, 360f * Time.deltaTime);
        life -= Time.deltaTime;
        if (life <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        IReadOnlyList<SchoolZombie> enemies = runtime.Enemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            SchoolZombie enemy = enemies[i];
            if (enemy == null || hitEnemies.Contains(enemy))
                continue;

            if (Vector2.Distance(transform.position, enemy.transform.position) < 0.55f)
            {
                hitEnemies.Add(enemy);
                enemy.TakeDamage(damage, direction * 0.28f);
                pierce--;
                if (pierce <= 0)
                {
                    Destroy(gameObject);
                    return;
                }
            }
        }
    }
}

public sealed class SkillPulse : MonoBehaviour
{
    readonly HashSet<SchoolZombie> hitEnemies = new HashSet<SchoolZombie>();

    SchoolSurvivorGame runtime;
    Transform player;
    SpriteRenderer spriteRenderer;
    SchoolSkillType hitType;
    bool followPlayer;
    float maxRadius;
    float duration;
    float damage;
    float knockback;
    float age;

    public void Init(SchoolSurvivorGame game, Transform owner, bool follow, float radius, float pulseDuration, float pulseDamage, float pulseKnockback, SchoolSkillType type)
    {
        runtime = game;
        player = owner;
        followPlayer = follow;
        maxRadius = radius;
        duration = pulseDuration;
        damage = pulseDamage;
        knockback = pulseKnockback;
        hitType = type;
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
            spriteRenderer.color = new Color(1f, 1f, 1f, 0.92f);
    }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / duration);
        float radius = Mathf.Lerp(0.35f, maxRadius, Mathf.SmoothStep(0f, 1f, t));

        if (followPlayer && player != null)
            transform.position = player.position;

        transform.localScale = Vector3.one * radius;
        transform.Rotate(0f, 0f, (followPlayer ? 520f : 160f) * Time.deltaTime);

        if (spriteRenderer != null)
            spriteRenderer.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.9f, 0f, t));

        IReadOnlyList<SchoolZombie> enemies = runtime.Enemies;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            SchoolZombie enemy = enemies[i];
            if (enemy == null || hitEnemies.Contains(enemy))
                continue;

            float distance = Vector2.Distance(transform.position, enemy.transform.position);
            if (distance < radius)
            {
                hitEnemies.Add(enemy);
                Vector2 push = ((Vector2)enemy.transform.position - (Vector2)transform.position).normalized * knockback;
                if (push.sqrMagnitude < 0.01f)
                    push = Random.insideUnitCircle.normalized * knockback;
                if (enemy.TryTimedHit(hitType, 0.05f))
                    enemy.TakeDamage(damage, push);
            }
        }

        if (age >= duration)
            Destroy(gameObject);
    }
}

public sealed class ExpShard : MonoBehaviour
{
    SchoolSurvivorGame runtime;
    Transform player;
    int value;

    public void Init(SchoolSurvivorGame game, Transform target, int xpValue)
    {
        runtime = game;
        player = target;
        value = xpValue;
    }

    void Update()
    {
        if (player == null)
            return;

        Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
        float distance = toPlayer.magnitude;
        if (distance < 4.2f)
            transform.position += (Vector3)(toPlayer.normalized * Mathf.Lerp(2.5f, 9.5f, 1f - distance / 4.2f) * Time.deltaTime);

        transform.Rotate(0f, 0f, 220f * Time.deltaTime);

        if (distance < 0.55f)
        {
            runtime.GainXp(value);
            runtime.RemovePickup(this);
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        if (runtime != null)
            runtime.RemovePickup(this);
    }
}
