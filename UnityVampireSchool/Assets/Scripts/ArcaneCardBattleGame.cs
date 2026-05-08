using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public enum ArcaneCardType
{
    StarBlade,
    CrimsonWard,
    MoonBloom,
    StormRaven,
    EmberDragon,
    CrystalEclipse
}

public sealed class ArcaneCardBattleGame : MonoBehaviour
{
    const int MaxHealth = 60;
    const int MaxHandSize = 7;
    const int InitialHandSize = 5;
    const int DrawPerTurn = 2;
    const int MaxMana = 8;
    const float AiPlayDelay = 0.55f;

    static ArcaneCardBattleGame instance;

    readonly List<CardDefinition> library = new List<CardDefinition>();
    readonly List<CardDefinition> playerDeck = new List<CardDefinition>();
    readonly List<CardDefinition> playerDiscard = new List<CardDefinition>();
    readonly List<CardDefinition> playerHand = new List<CardDefinition>();
    readonly List<CardDefinition> aiDeck = new List<CardDefinition>();
    readonly List<CardDefinition> aiDiscard = new List<CardDefinition>();
    readonly List<CardDefinition> aiHand = new List<CardDefinition>();
    readonly List<string> battleLog = new List<string>();

    Camera mainCamera;
    Sprite boardSprite;
    Sprite[] cardArtSprites;

    Canvas canvas;
    Transform playerHandRoot;
    Transform aiHandRoot;
    Text titleText;
    Text turnText;
    Text playerHealthText;
    Text aiHealthText;
    Text playerManaText;
    Text aiManaText;
    Text playerBlockText;
    Text aiBlockText;
    Text playerDeckText;
    Text aiDeckText;
    Text logText;
    Image playerHealthFill;
    Image aiHealthFill;
    Image playerManaFill;
    Image aiManaFill;
    Button endTurnButton;
    GameObject gameOverPanel;
    Text gameOverText;

    int playerHealth;
    int aiHealth;
    int playerBlock;
    int aiBlock;
    int playerMana;
    int aiMana;
    int playerTurnNumber;
    int aiTurnNumber;
    bool playerTurn;
    bool resolving;
    bool gameOver;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindObjectOfType<ArcaneCardBattleGame>() != null)
            return;

        GameObject host = new GameObject("Arcane Card Battle Runtime");
        host.AddComponent<ArcaneCardBattleGame>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        Time.timeScale = 1f;
        BuildLibrary();
        LoadGeneratedArt();
        BuildWorld();
        BuildHud();
        NewGame();
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    void BuildLibrary()
    {
        library.Clear();
        library.Add(new CardDefinition(ArcaneCardType.StarBlade, "Star Blade", 1, 7, 0, 0, 0, "Deal 7 damage.", 0, new Color(0.35f, 0.72f, 1f)));
        library.Add(new CardDefinition(ArcaneCardType.CrimsonWard, "Crimson Ward", 1, 0, 9, 0, 0, "Gain 9 block.", 1, new Color(1f, 0.22f, 0.28f)));
        library.Add(new CardDefinition(ArcaneCardType.MoonBloom, "Moon Bloom", 1, 0, 3, 5, 0, "Heal 5 and gain 3 block.", 2, new Color(0.82f, 0.92f, 1f)));
        library.Add(new CardDefinition(ArcaneCardType.StormRaven, "Storm Raven", 2, 5, 0, 0, 1, "Deal 5 damage. Draw 1.", 3, new Color(0.45f, 0.58f, 1f)));
        library.Add(new CardDefinition(ArcaneCardType.EmberDragon, "Ember Dragon", 3, 15, 0, 0, 0, "Deal 15 damage.", 4, new Color(1f, 0.46f, 0.12f)));
        library.Add(new CardDefinition(ArcaneCardType.CrystalEclipse, "Crystal Eclipse", 2, 8, 5, 0, 0, "Deal 8 damage and gain 5 block.", 5, new Color(0.74f, 0.35f, 1f)));
    }

    void LoadGeneratedArt()
    {
        boardSprite = LoadSprite("battle_board", 100f, new Color(0.06f, 0.08f, 0.13f));
        Texture2D atlas = LoadTexture("card_art_atlas");
        cardArtSprites = SliceCardAtlas(atlas, 3, 2);
    }

    Sprite LoadSprite(string resourceName, float pixelsPerUnit, Color fallbackColor)
    {
        string path = "Sprites/" + resourceName;
        Sprite importedSprite = Resources.Load<Sprite>(path);
        if (importedSprite != null)
            return importedSprite;

        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture != null)
        {
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit);
        }

        return CreateSolidSprite(fallbackColor, pixelsPerUnit);
    }

    Texture2D LoadTexture(string resourceName)
    {
        string path = "Sprites/" + resourceName;
        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture != null)
            return texture;

        Sprite sprite = Resources.Load<Sprite>(path);
        return sprite != null ? sprite.texture : null;
    }

    Sprite[] SliceCardAtlas(Texture2D atlas, int columns, int rows)
    {
        Sprite[] result = new Sprite[columns * rows];
        if (atlas == null)
        {
            for (int i = 0; i < result.Length; i++)
                result[i] = CreateSolidSprite(library[i % library.Count].Accent, 512f);
            return result;
        }

        int cellWidth = atlas.width / columns;
        int cellHeight = atlas.height / rows;
        int index = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                int unityRow = rows - 1 - row;
                Rect rect = new Rect(column * cellWidth, unityRow * cellHeight, cellWidth, cellHeight);
                result[index] = Sprite.Create(atlas, rect, new Vector2(0.5f, 0.5f), 512f);
                index++;
            }
        }

        return result;
    }

    Sprite CreateSolidSprite(Color color, float pixelsPerUnit)
    {
        Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[16];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = color;

        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), pixelsPerUnit);
    }

    void BuildWorld()
    {
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.transform.SetParent(transform, false);
        mainCamera = cameraObject.AddComponent<Camera>();
        mainCamera.tag = "MainCamera";
        mainCamera.orthographic = true;
        mainCamera.orthographicSize = 5.1f;
        mainCamera.backgroundColor = new Color(0.03f, 0.035f, 0.055f);
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        cameraObject.AddComponent<AudioListener>();

        GameObject boardObject = new GameObject("Generated Arcane Battle Board");
        boardObject.transform.SetParent(transform, false);
        SpriteRenderer boardRenderer = boardObject.AddComponent<SpriteRenderer>();
        boardRenderer.sprite = boardSprite;
        boardRenderer.sortingOrder = -100;
        FitSpriteToCamera(boardObject.transform, boardSprite);
    }

    void FitSpriteToCamera(Transform target, Sprite sprite)
    {
        if (mainCamera == null || sprite == null)
            return;

        float visibleHeight = mainCamera.orthographicSize * 2f;
        float visibleWidth = visibleHeight * 16f / 9f;
        float scale = Mathf.Max(visibleWidth / Mathf.Max(0.01f, sprite.bounds.size.x), visibleHeight / Mathf.Max(0.01f, sprite.bounds.size.y));
        target.localScale = Vector3.one * scale;
    }

    void BuildHud()
    {
        EnsureEventSystem();

        GameObject canvasObject = new GameObject("Arcane Card Battle HUD");
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        BuildTopHud(canvasObject.transform);
        BuildCenterHud(canvasObject.transform);
        BuildPlayerHud(canvasObject.transform);
        BuildGameOverPanel(canvasObject.transform);
    }

    void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null)
            return;

        GameObject eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<StandaloneInputModule>();
    }

    void BuildTopHud(Transform parent)
    {
        GameObject topBar = CreatePanel("AI Status Bar", parent, new Color(0.08f, 0.025f, 0.035f, 0.84f));
        SetRect(topBar.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 122f));

        titleText = CreateText("Title", topBar.transform, "ARCANE SINGLE DUEL", 28, TextAnchor.MiddleCenter);
        titleText.color = new Color(1f, 0.84f, 0.42f);
        SetRect(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(420f, 38f));

        aiHealthText = CreateText("AI HP Text", topBar.transform, "AI HP", 22, TextAnchor.MiddleLeft);
        SetRect(aiHealthText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 16f), new Vector2(240f, 32f));
        aiHealthFill = CreateProgressBar("AI HP Bar", topBar.transform, new Color(0.96f, 0.16f, 0.26f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(238f, 16f), new Vector2(330f, 20f));

        aiManaText = CreateText("AI Mana Text", topBar.transform, "AI Mana", 18, TextAnchor.MiddleLeft);
        aiManaText.color = new Color(0.68f, 0.92f, 1f);
        SetRect(aiManaText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, -22f), new Vector2(190f, 28f));
        aiManaFill = CreateProgressBar("AI Mana Bar", topBar.transform, new Color(0.16f, 0.78f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(238f, -22f), new Vector2(250f, 14f));

        aiBlockText = CreateText("AI Block", topBar.transform, "Block 0", 18, TextAnchor.MiddleLeft);
        aiBlockText.color = new Color(1f, 0.86f, 0.46f);
        SetRect(aiBlockText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-380f, 20f), new Vector2(140f, 28f));

        aiDeckText = CreateText("AI Deck", topBar.transform, "Deck 0", 18, TextAnchor.MiddleLeft);
        aiDeckText.color = new Color(0.82f, 0.88f, 1f);
        SetRect(aiDeckText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-230f, 20f), new Vector2(190f, 28f));

        GameObject aiHandObject = new GameObject("AI Hand", typeof(RectTransform));
        aiHandObject.transform.SetParent(parent, false);
        aiHandRoot = aiHandObject.transform;
        SetRect((RectTransform)aiHandRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -184f), new Vector2(720f, 110f));
    }

    void BuildCenterHud(Transform parent)
    {
        turnText = CreateText("Turn Banner", parent, "", 30, TextAnchor.MiddleCenter);
        turnText.color = new Color(1f, 0.93f, 0.62f);
        SetRect(turnText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(520f, 48f));

        GameObject logPanel = CreatePanel("Battle Log Panel", parent, new Color(0.025f, 0.03f, 0.048f, 0.68f));
        SetRect(logPanel.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-200f, -12f), new Vector2(350f, 178f));
        logText = CreateText("Battle Log", logPanel.transform, "", 18, TextAnchor.UpperLeft);
        logText.color = new Color(0.88f, 0.91f, 1f);
        SetRect(logText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -20f));
    }

    void BuildPlayerHud(Transform parent)
    {
        GameObject playerBar = CreatePanel("Player Status Bar", parent, new Color(0.025f, 0.055f, 0.082f, 0.86f));
        SetRect(playerBar.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 132f));

        playerHealthText = CreateText("Player HP Text", playerBar.transform, "Player HP", 22, TextAnchor.MiddleLeft);
        SetRect(playerHealthText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 28f), new Vector2(250f, 32f));
        playerHealthFill = CreateProgressBar("Player HP Bar", playerBar.transform, new Color(0.12f, 0.92f, 0.52f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(270f, 28f), new Vector2(350f, 20f));

        playerManaText = CreateText("Player Mana Text", playerBar.transform, "Mana", 18, TextAnchor.MiddleLeft);
        playerManaText.color = new Color(0.68f, 0.92f, 1f);
        SetRect(playerManaText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, -14f), new Vector2(190f, 28f));
        playerManaFill = CreateProgressBar("Player Mana Bar", playerBar.transform, new Color(0.16f, 0.78f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(270f, -14f), new Vector2(270f, 14f));

        playerBlockText = CreateText("Player Block", playerBar.transform, "Block 0", 18, TextAnchor.MiddleLeft);
        playerBlockText.color = new Color(1f, 0.86f, 0.46f);
        SetRect(playerBlockText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(570f, 8f), new Vector2(150f, 30f));

        playerDeckText = CreateText("Player Deck", playerBar.transform, "Deck 0", 18, TextAnchor.MiddleLeft);
        playerDeckText.color = new Color(0.82f, 0.88f, 1f);
        SetRect(playerDeckText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(720f, 8f), new Vector2(220f, 30f));

        GameObject buttonObject = CreatePanel("End Turn Button", playerBar.transform, new Color(0.16f, 0.42f, 0.86f, 0.96f));
        SetRect(buttonObject.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-126f, 8f), new Vector2(190f, 58f));
        endTurnButton = buttonObject.AddComponent<Button>();
        endTurnButton.targetGraphic = buttonObject.GetComponent<Image>();
        endTurnButton.onClick.AddListener(EndPlayerTurn);
        Text buttonText = CreateText("End Turn Text", buttonObject.transform, "END TURN", 22, TextAnchor.MiddleCenter);
        buttonText.color = Color.white;
        SetRect(buttonText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        GameObject playerHandObject = new GameObject("Player Hand", typeof(RectTransform));
        playerHandObject.transform.SetParent(parent, false);
        playerHandRoot = playerHandObject.transform;
        SetRect((RectTransform)playerHandRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 260f), new Vector2(1280f, 260f));
    }

    void BuildGameOverPanel(Transform parent)
    {
        gameOverPanel = CreatePanel("Game Over Panel", parent, new Color(0f, 0f, 0f, 0.78f));
        RectTransform panelRect = gameOverPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        gameOverText = CreateText("Result Text", gameOverPanel.transform, "", 44, TextAnchor.MiddleCenter);
        gameOverText.color = new Color(1f, 0.88f, 0.48f);
        SetRect(gameOverText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 42f), new Vector2(760f, 150f));

        GameObject restartObject = CreatePanel("Restart Button", gameOverPanel.transform, new Color(0.2f, 0.48f, 0.92f, 0.98f));
        SetRect(restartObject.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(230f, 62f));
        Button restartButton = restartObject.AddComponent<Button>();
        restartButton.targetGraphic = restartObject.GetComponent<Image>();
        restartButton.onClick.AddListener(NewGame);
        Text restartText = CreateText("Restart Text", restartObject.transform, "RESTART", 23, TextAnchor.MiddleCenter);
        SetRect(restartText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        gameOverPanel.SetActive(false);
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

    Text CreateText(string objectName, Transform parent, string content, int fontSize, TextAnchor alignment)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Text text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    Image CreateProgressBar(string objectName, Transform parent, Color fillColor, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        GameObject backing = CreatePanel(objectName + " Back", parent, new Color(0f, 0f, 0f, 0.38f));
        SetRect(backing.GetComponent<RectTransform>(), anchorMin, anchorMax, new Vector2(0.5f, 0.5f), position, size);

        GameObject fillObject = CreatePanel(objectName + " Fill", backing.transform, fillColor);
        Image fill = fillObject.GetComponent<Image>();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        SetRect(fill.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        return fill;
    }

    void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    void NewGame()
    {
        StopAllCoroutines();
        playerDeck.Clear();
        playerDiscard.Clear();
        playerHand.Clear();
        aiDeck.Clear();
        aiDiscard.Clear();
        aiHand.Clear();
        battleLog.Clear();

        BuildDeck(playerDeck);
        BuildDeck(aiDeck);
        Shuffle(playerDeck);
        Shuffle(aiDeck);

        playerHealth = MaxHealth;
        aiHealth = MaxHealth;
        playerBlock = 0;
        aiBlock = 0;
        playerMana = 0;
        aiMana = 0;
        playerTurnNumber = 1;
        aiTurnNumber = 1;
        gameOver = false;
        resolving = false;
        playerTurn = true;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        DrawCards(playerDeck, playerDiscard, playerHand, InitialHandSize);
        DrawCards(aiDeck, aiDiscard, aiHand, InitialHandSize);
        AddLog("The AI oracle accepts your challenge.");
        StartPlayerTurn(false);
    }

    void BuildDeck(List<CardDefinition> deck)
    {
        AddCopies(deck, FindCard(ArcaneCardType.StarBlade), 3);
        AddCopies(deck, FindCard(ArcaneCardType.CrimsonWard), 3);
        AddCopies(deck, FindCard(ArcaneCardType.MoonBloom), 2);
        AddCopies(deck, FindCard(ArcaneCardType.StormRaven), 2);
        AddCopies(deck, FindCard(ArcaneCardType.EmberDragon), 2);
        AddCopies(deck, FindCard(ArcaneCardType.CrystalEclipse), 2);
    }

    CardDefinition FindCard(ArcaneCardType type)
    {
        for (int i = 0; i < library.Count; i++)
        {
            if (library[i].Type == type)
                return library[i];
        }

        return library[0];
    }

    void AddCopies(List<CardDefinition> deck, CardDefinition card, int copies)
    {
        for (int i = 0; i < copies; i++)
            deck.Add(card);
    }

    void Shuffle(List<CardDefinition> deck)
    {
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int swap = Random.Range(0, i + 1);
            CardDefinition temp = deck[i];
            deck[i] = deck[swap];
            deck[swap] = temp;
        }
    }

    void StartPlayerTurn(bool drawForTurn)
    {
        if (gameOver)
            return;

        playerTurn = true;
        resolving = false;
        playerBlock = 0;
        playerMana = ManaForTurn(playerTurnNumber);
        if (drawForTurn)
            DrawCards(playerDeck, playerDiscard, playerHand, DrawPerTurn);

        AddLog("Turn " + playerTurnNumber + ": your mana is restored.");
        RenderAll();
    }

    int ManaForTurn(int turnNumber)
    {
        return Mathf.Min(MaxMana, 3 + (turnNumber - 1) / 2);
    }

    void DrawCards(List<CardDefinition> deck, List<CardDefinition> discard, List<CardDefinition> hand, int amount)
    {
        for (int i = 0; i < amount; i++)
        {
            if (deck.Count == 0)
            {
                if (discard.Count == 0)
                    return;

                deck.AddRange(discard);
                discard.Clear();
                Shuffle(deck);
            }

            CardDefinition card = deck[0];
            deck.RemoveAt(0);
            if (hand.Count < MaxHandSize)
                hand.Add(card);
            else
                discard.Add(card);
        }
    }

    void EndPlayerTurn()
    {
        if (!playerTurn || resolving || gameOver)
            return;

        playerTurn = false;
        resolving = true;
        AddLog("You end the turn.");
        RenderAll();
        StartCoroutine(AiTurnRoutine());
    }

    IEnumerator AiTurnRoutine()
    {
        yield return new WaitForSeconds(0.35f);

        aiBlock = 0;
        aiMana = ManaForTurn(aiTurnNumber);
        DrawCards(aiDeck, aiDiscard, aiHand, aiTurnNumber == 1 ? 1 : DrawPerTurn);
        AddLog("AI turn " + aiTurnNumber + " begins.");
        RenderAll();
        yield return new WaitForSeconds(AiPlayDelay);

        int guard = 0;
        while (!gameOver && aiMana > 0 && guard < 12)
        {
            guard++;
            int index = ChooseAiCard();
            if (index < 0)
                break;

            CardDefinition card = aiHand[index];
            aiHand.RemoveAt(index);
            aiDiscard.Add(card);
            aiMana -= card.Cost;
            AddLog("AI casts " + card.Name + ".");
            ResolveCard(card, false);
            RenderAll();
            yield return new WaitForSeconds(AiPlayDelay);
        }

        if (!gameOver)
        {
            aiTurnNumber++;
            playerTurnNumber++;
            StartPlayerTurn(true);
        }
    }

    int ChooseAiCard()
    {
        int bestIndex = -1;
        int bestScore = -9999;

        for (int i = 0; i < aiHand.Count; i++)
        {
            CardDefinition card = aiHand[i];
            if (card.Cost > aiMana)
                continue;

            int score = card.Damage * 3 + card.Block * 2 + card.Draw * 6 - card.Cost * 2;
            if (aiHealth < MaxHealth)
                score += card.Heal * (aiHealth <= 24 ? 5 : 2);
            else
                score -= card.Heal * 2;

            if (playerHealth <= Mathf.Max(0, card.Damage - playerBlock))
                score += 1000;
            if (aiHealth <= 18 && card.Block > 0)
                score += card.Block * 2;
            if (aiBlock >= 16 && card.Damage == 0)
                score -= 8;

            score += Random.Range(0, 4);
            if (score > bestScore)
            {
                bestScore = score;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    void PlayPlayerCard(CardDefinition card)
    {
        if (!playerTurn || resolving || gameOver || card == null)
            return;

        if (card.Cost > playerMana)
        {
            AddLog(card.Name + " needs more mana.");
            RenderAll();
            return;
        }

        int index = playerHand.IndexOf(card);
        if (index < 0)
            return;

        playerHand.RemoveAt(index);
        playerDiscard.Add(card);
        playerMana -= card.Cost;
        AddLog("You cast " + card.Name + ".");
        ResolveCard(card, true);
        RenderAll();
    }

    void ResolveCard(CardDefinition card, bool byPlayer)
    {
        if (card.Damage > 0)
            DealDamage(byPlayer, card.Damage);

        if (card.Block > 0)
        {
            if (byPlayer)
                playerBlock += card.Block;
            else
                aiBlock += card.Block;
        }

        if (card.Heal > 0)
        {
            if (byPlayer)
                playerHealth = Mathf.Min(MaxHealth, playerHealth + card.Heal);
            else
                aiHealth = Mathf.Min(MaxHealth, aiHealth + card.Heal);
        }

        if (card.Draw > 0)
        {
            if (byPlayer)
                DrawCards(playerDeck, playerDiscard, playerHand, card.Draw);
            else
                DrawCards(aiDeck, aiDiscard, aiHand, card.Draw);
        }

        CheckGameOver();
    }

    void DealDamage(bool byPlayer, int amount)
    {
        if (byPlayer)
        {
            int absorbed = Mathf.Min(aiBlock, amount);
            aiBlock -= absorbed;
            aiHealth = Mathf.Max(0, aiHealth - (amount - absorbed));
        }
        else
        {
            int absorbed = Mathf.Min(playerBlock, amount);
            playerBlock -= absorbed;
            playerHealth = Mathf.Max(0, playerHealth - (amount - absorbed));
        }
    }

    void CheckGameOver()
    {
        if (gameOver)
            return;

        if (aiHealth <= 0)
        {
            ShowGameOver(true);
            return;
        }

        if (playerHealth <= 0)
            ShowGameOver(false);
    }

    void ShowGameOver(bool playerWon)
    {
        gameOver = true;
        playerTurn = false;
        resolving = false;
        StopAllCoroutines();
        AddLog(playerWon ? "Victory." : "Defeat.");
        RenderAll();

        gameOverText.text = playerWon ? "VICTORY\nThe AI oracle is defeated." : "DEFEAT\nThe AI oracle overwhelms you.";
        gameOverPanel.SetActive(true);
    }

    void AddLog(string line)
    {
        battleLog.Insert(0, line);
        while (battleLog.Count > 6)
            battleLog.RemoveAt(battleLog.Count - 1);
    }

    void RenderAll()
    {
        RenderStats();
        RenderPlayerHand();
        RenderAiHand();
    }

    void RenderStats()
    {
        titleText.text = "ARCANE SINGLE DUEL";
        turnText.text = gameOver ? "" : (playerTurn ? "YOUR TURN" : "AI THINKING");

        playerHealthText.text = "Player HP " + playerHealth + "/" + MaxHealth;
        aiHealthText.text = "AI HP " + aiHealth + "/" + MaxHealth;
        playerHealthFill.fillAmount = playerHealth / (float)MaxHealth;
        aiHealthFill.fillAmount = aiHealth / (float)MaxHealth;

        int playerManaCap = ManaForTurn(playerTurnNumber);
        int aiManaCap = ManaForTurn(aiTurnNumber);
        playerManaText.text = "Mana " + playerMana + "/" + playerManaCap;
        aiManaText.text = "AI Mana " + aiMana + "/" + aiManaCap;
        playerManaFill.fillAmount = playerManaCap <= 0 ? 0f : playerMana / (float)playerManaCap;
        aiManaFill.fillAmount = aiManaCap <= 0 ? 0f : aiMana / (float)aiManaCap;

        playerBlockText.text = "Block " + playerBlock;
        aiBlockText.text = "Block " + aiBlock;
        playerDeckText.text = "Deck " + playerDeck.Count + "  Discard " + playerDiscard.Count;
        aiDeckText.text = "Deck " + aiDeck.Count + "  Discard " + aiDiscard.Count;
        logText.text = string.Join("\n", battleLog.ToArray());

        endTurnButton.interactable = playerTurn && !resolving && !gameOver;
    }

    void RenderPlayerHand()
    {
        ClearChildren(playerHandRoot);

        int count = playerHand.Count;
        float spacing = count <= 5 ? 186f : 154f;
        float cardWidth = count <= 5 ? 168f : 146f;
        float cardHeight = count <= 5 ? 238f : 218f;
        float startX = -(count - 1) * spacing * 0.5f;

        for (int i = 0; i < count; i++)
        {
            CardDefinition card = playerHand[i];
            GameObject cardObject = BuildCardView(card, playerHandRoot, cardWidth, cardHeight, true);
            RectTransform rect = cardObject.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(startX + i * spacing, 0f);
        }
    }

    void RenderAiHand()
    {
        ClearChildren(aiHandRoot);

        int count = aiHand.Count;
        float spacing = 74f;
        float startX = -(count - 1) * spacing * 0.5f;

        for (int i = 0; i < count; i++)
        {
            GameObject cardBack = CreatePanel("AI Card Back", aiHandRoot, new Color(0.12f, 0.035f, 0.055f, 0.92f));
            RectTransform rect = cardBack.GetComponent<RectTransform>();
            SetRect(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(startX + i * spacing, 0f), new Vector2(62f, 92f));

            Image shine = CreateImage("Back Emblem", cardBack.transform, GetCardArtSprite(i % cardArtSprites.Length));
            shine.color = new Color(1f, 1f, 1f, 0.34f);
            SetRect(shine.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -10f));
        }
    }

    GameObject BuildCardView(CardDefinition card, Transform parent, float width, float height, bool interactive)
    {
        bool playable = interactive && playerTurn && !resolving && !gameOver && card.Cost <= playerMana;
        Color baseColor = playable ? new Color(0.075f, 0.085f, 0.13f, 0.98f) : new Color(0.045f, 0.05f, 0.068f, 0.92f);
        GameObject cardObject = CreatePanel("Card " + card.Name, parent, baseColor);
        RectTransform rect = cardObject.GetComponent<RectTransform>();
        SetRect(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));

        Image frame = cardObject.GetComponent<Image>();
        frame.color = baseColor;

        GameObject accent = CreatePanel("Accent", cardObject.transform, card.Accent);
        Image accentImage = accent.GetComponent<Image>();
        accentImage.color = new Color(card.Accent.r, card.Accent.g, card.Accent.b, playable ? 0.95f : 0.42f);
        SetRect(accent.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(8f, 0f));

        Image art = CreateImage("Art", cardObject.transform, GetCardArtSprite(card.ArtIndex));
        art.color = playable ? Color.white : new Color(0.55f, 0.58f, 0.64f, 0.86f);
        SetRect(art.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(8f, -58f), new Vector2(width - 34f, height * 0.45f));

        GameObject costGem = CreatePanel("Cost Gem", cardObject.transform, new Color(0.08f, 0.42f, 0.92f, playable ? 1f : 0.55f));
        SetRect(costGem.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(25f, -25f), new Vector2(42f, 42f));
        Text costText = CreateText("Cost", costGem.transform, card.Cost.ToString(), 24, TextAnchor.MiddleCenter);
        SetRect(costText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        Text nameText = CreateText("Name", cardObject.transform, card.Name, width < 160f ? 15 : 17, TextAnchor.MiddleCenter);
        nameText.color = playable ? Color.white : new Color(0.72f, 0.76f, 0.84f);
        SetRect(nameText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8f, -14f), new Vector2(-28f, 34f));

        Text rulesText = CreateText("Rules", cardObject.transform, card.Description, width < 160f ? 13 : 14, TextAnchor.UpperCenter);
        rulesText.color = playable ? new Color(0.84f, 0.88f, 1f) : new Color(0.56f, 0.60f, 0.68f);
        SetRect(rulesText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(8f, 48f), new Vector2(-28f, 58f));

        Text statText = CreateText("Stats", cardObject.transform, StatLine(card), width < 160f ? 13 : 14, TextAnchor.MiddleCenter);
        statText.color = new Color(1f, 0.88f, 0.45f);
        SetRect(statText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(8f, 20f), new Vector2(-28f, 24f));

        if (interactive)
        {
            Button button = cardObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.interactable = playable;
            CardDefinition selected = card;
            button.onClick.AddListener(delegate { PlayPlayerCard(selected); });
        }

        return cardObject;
    }

    string StatLine(CardDefinition card)
    {
        List<string> parts = new List<string>();
        if (card.Damage > 0)
            parts.Add("ATK " + card.Damage);
        if (card.Block > 0)
            parts.Add("BLK " + card.Block);
        if (card.Heal > 0)
            parts.Add("HEAL " + card.Heal);
        if (card.Draw > 0)
            parts.Add("DRAW " + card.Draw);
        return string.Join("  ", parts.ToArray());
    }

    Sprite GetCardArtSprite(int index)
    {
        if (cardArtSprites == null || cardArtSprites.Length == 0)
            return null;

        int safeIndex = Mathf.Abs(index) % cardArtSprites.Length;
        return cardArtSprites[safeIndex];
    }

    void ClearChildren(Transform parent)
    {
        if (parent == null)
            return;

        for (int i = parent.childCount - 1; i >= 0; i--)
            Destroy(parent.GetChild(i).gameObject);
    }

    sealed class CardDefinition
    {
        public readonly ArcaneCardType Type;
        public readonly string Name;
        public readonly int Cost;
        public readonly int Damage;
        public readonly int Block;
        public readonly int Heal;
        public readonly int Draw;
        public readonly string Description;
        public readonly int ArtIndex;
        public readonly Color Accent;

        public CardDefinition(ArcaneCardType type, string name, int cost, int damage, int block, int heal, int draw, string description, int artIndex, Color accent)
        {
            Type = type;
            Name = name;
            Cost = cost;
            Damage = damage;
            Block = block;
            Heal = heal;
            Draw = draw;
            Description = description;
            ArtIndex = artIndex;
            Accent = accent;
        }
    }
}
