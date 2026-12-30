using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public sealed partial class BongoPulse
{
    Component window;
    Toggle tab, settingsTab, gameHotkeys, enableBox, autoBox, multiplayerBox, allWaifusBox;
    RectTransform page;
    TMP_FontAsset font;
    TMP_Text message, power, length, hints, testLabel;
    RectTransform shortcutPanel;
    RectTransform[] settingsRows, boostRows;
    TMP_Text multiplierLabel, secondsLabel, boostPreview, testClimaxLabel;
    Button testClimax;
    Slider multiplierSlider, secondsSlider;
    bool boostPage;
    bool? showingShortcuts;
    Transform sliderTemplate, buttonTemplate;
    Toggle tlsBox;
    TMP_InputField hostBox, portBox;
    Slider powerSlider, timeSlider;
    Button testButton, saveButton;
    bool failed, canPulse;
    float nextSearch;

    static readonly Color inset = new Color(0, 0, 0);
    static readonly Color rowColor = new Color(.38f, .38f, .38f);
    static T Field<T>(object target, string key) where T : class
    {
        return AccessTools.Field(target.GetType(), key).GetValue(target) as T;
    }
    static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
    }
    static RectTransform Node(Transform root, string title, float x, float y, float w, float h)
    {
        var obj = new GameObject(title, typeof(RectTransform));
        obj.layer = root.gameObject.layer;
        var r = (RectTransform)obj.transform;
        r.SetParent(root, false);
        Place(r, x, y, w, h);
        return r;
    }
    static Image Paint(RectTransform r, Color color)
    {
        var img = r.gameObject.AddComponent<Image>(); img.color = color; return img;
    }
    TMP_Text Label(Transform root, string value, float x, float y, float width, float size, Color color, bool center = false)
    {
        var t = Node(root, "Label", x, y, width, 34).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font; t.fontSize = size; t.color = color; t.raycastTarget = false;
        t.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        t.text = value; return t;
    }
    // Share sprite geometry without copying game actions, tooltips or localization events.
    static Image Surface(Transform source, RectTransform rect, Color tint)
    {
        var original = source.GetComponent<Image>();
        var image = Paint(rect, tint);
        image.sprite = original.sprite;
        image.type = original.type;
        image.pixelsPerUnitMultiplier = original.pixelsPerUnitMultiplier;
        return image;
    }
    Image Frame(RectTransform row, Transform source, float width)
    {
        Surface(source.Find("BG"), Node(row, "BG", 0, 0, width, 50), new Color(.09f,.09f,.09f));
        return Surface(source.Find("BG/BG (1)"), Node(row, "Inner", 0, 0, width-6, 44), rowColor);
    }
    TMP_Text RowTitle(RectTransform row, string caption, float width=279)
    {
        Frame(row, gameHotkeys.transform, 459);
        var title = Node(row, "BGTitle", -224.5f+width/2, 0, width, 40);
        Surface(gameHotkeys.transform.Find("BGTitle"),title,inset);
        var label = Label(title, caption.ToUpperInvariant(), 0, 0, width-20, 23, Color.white);
        label.enableAutoSizing=true;
        label.fontSizeMin=15; label.fontSizeMax=23;
        label.textWrappingMode=TextWrappingModes.NoWrap;
        return label;
    }
    Button ActionButton(RectTransform actions, string title, float x, float width, UnityEngine.Events.UnityAction click)
    {
        var r=Node(actions,title,x,0,width,50);
        var bg=Frame(r,buttonTemplate,width);
        var b=r.gameObject.AddComponent<Button>();
        b.targetGraphic=bg;
        Label(r,title.ToUpperInvariant(),0,0,width-12,20,Color.white,true);
        b.onClick.AddListener(click);
        return b;
    }
    TMP_InputField InputBox(RectTransform address, TMP_InputField template, string name, float x, float width, string value, int limit)
    {
        var input = Instantiate(template, address, false);
        input.name = name;
        Place((RectTransform)input.transform, x, 0, width, 36);
        input.onValueChanged = new TMP_InputField.OnChangeEvent();
        input.onEndEdit = new TMP_InputField.SubmitEvent();
        input.onSubmit = new TMP_InputField.SubmitEvent();
        input.characterLimit = limit;
        input.contentType = TMP_InputField.ContentType.Standard;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.readOnly = false;
        if (input.placeholder) input.placeholder.gameObject.SetActive(false);
        input.SetTextWithoutNotify(value);
        input.gameObject.SetActive(true);
        return input;
    }
    Slider Range(string name, float y, int low, int high, int value, out TMP_Text caption)
    {
        var row=Node(page,name,0,y,469,54);
        caption=RowTitle(row,name);
        var rail=Instantiate(sliderTemplate,row,false);
        Place((RectTransform)rail,145,0,140,20);
        var knob=rail.Find("Handle Slide Area/Handle").GetComponent<Image>();
        var slider=row.gameObject.AddComponent<Slider>();
        slider.targetGraphic=knob;
        slider.handleRect=knob.rectTransform;
        slider.fillRect=(RectTransform)rail.Find("Fill Area/Fill");
        slider.minValue=low; slider.maxValue=high; slider.wholeNumbers=true;
        slider.SetValueWithoutNotify(value);
        return slider;
    }
    Toggle CheckRow(string caption, float y, bool initial, UnityEngine.Events.UnityAction<bool> change)
    {
        var row = Node(page, caption, 0, y, 469, 54);
        RowTitle(row,caption);
        var box = Instantiate(gameHotkeys.transform.Find("Background"), row, false);
        Place((RectTransform)box, 191, 0, 30, 30);
        var target = box.GetComponent<Image>();
        var mark = box.Find("Checkmark").GetComponent<Image>();
        target.raycastTarget = true;
        target.color = Color.white;
        mark.color = new Color(.12f, .14f, .18f);
        var toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = target;
        toggle.graphic = mark;
        toggle.SetIsOnWithoutNotify(initial);
        mark.canvasRenderer.SetAlpha(initial ? 1f : 0f);

        toggle.onValueChanged.AddListener(change);
        return toggle;
    }
    void BuildShortcuts(object controller)
    {
        var panelSource = Field<GameObject>(controller, "hotkeyHintPanel");
        var source = panelSource ? panelSource.transform : gameHotkeys.transform;
        if (!source.Find("BG/BG (1)") || !source.Find("BGTitle")) source = gameHotkeys.transform;
        var windows = Field<GameObject>(controller, "hotkeyHintWindows");
        var original = windows ? windows.GetComponentInChildren<TMP_Text>(true) : null;
        if (!original) original = gameHotkeys.transform.Find("BGTitle/Title").GetComponent<TMP_Text>();
        shortcutPanel = Node(page, "Hotkey hints", 0, -237, 469, 80);
        Surface(source.Find("BG"), Node(shortcutPanel, "BG", 0, 0, 459, 80), new Color(.09f,.09f,.09f));
        Surface(source.Find("BG/BG (1)"), Node(shortcutPanel, "Inner", 0, 0, 453, 74), rowColor);
        Surface(source.Find("BGTitle"), Node(shortcutPanel, "BGTitle", 0, 0, 449, 70), inset);
        hints = Label(shortcutPanel, "F9: TOGGLE LOVENSE\nF10: STOP", 0, 0, 409, original.fontSize, Color.white);
        hints.rectTransform.sizeDelta = new Vector2(409, 60);
        hints.font = original.font;
        hints.fontStyle = original.fontStyle;
        hints.lineSpacing = original.lineSpacing;
        hints.enableAutoSizing = true;
        hints.fontSizeMax = original.fontSize;
        hints.fontSizeMin = 16;
        hints.textWrappingMode = TextWrappingModes.NoWrap;
    }
    void LayoutShortcuts(bool show)
    {
        if (showingShortcuts == show) return;
        showingShortcuts = show;
        shortcutPanel.gameObject.SetActive(show);
        // Restore the original row spacing when shortcuts are hidden.
        for (int i = 0; i < settingsRows.Length; i++)
        {
            var row = settingsRows[i];
            row.anchoredPosition = new Vector2(row.anchoredPosition.x, show ? 252 - 50*i : 247 - 55*i);
        }
        message.rectTransform.anchoredPosition = new Vector2(0, show ? -185 : -235);
    }
    void SelectBoost(bool show)
    {
        boostPage = show;
        // The master switch, status and shortcut legend stay available on both pages.
        for (int i=1; i<settingsRows.Length; i++) settingsRows[i].gameObject.SetActive(!show);
        foreach (var row in boostRows) row.gameObject.SetActive(show);
    }
    void BuildBoost()
    {
        var heading = Label(page,"CLIMAX BOOST",0,187,440,24,Color.white,true);
        var enabledBox = CheckRow("Climax boost",129,boostEnabled,on=>{
            boostSetting.Value = boostEnabled = on;
            if (!on) CancelBoost();
        });
        multiplierSlider = Range("Multiplier",74,1,5,multiplier,out multiplierLabel);
        secondsSlider = Range("Boost duration",19,1,15,boostSeconds,out secondsLabel);
        multiplierSlider.onValueChanged.AddListener(v=>multiplierSetting.Value=multiplier=(int)v);
        secondsSlider.onValueChanged.AddListener(v=>secondsSetting.Value=boostSeconds=(int)v);
        boostPreview = Label(page,"",0,-33,452,19,Color.white,true);
        var note = Label(page,"Only when your own heart bar fills",0,-74,452,17,Color.white,true);
        var actions = Node(page,"Boost actions",0,-136,459,50);
        ActionButton(actions,"Back",-153,153,delegate { SelectBoost(false); });
        testClimax = ActionButton(actions,"Test climax",80,299,delegate {
            if (boost != null) CancelBoost();
            else if (testClimaxLabel.text == "TEST CLIMAX") StartBoost();
        });
        testClimaxLabel = testClimax.GetComponentInChildren<TMP_Text>(true);
        boostRows = new[] { heading.rectTransform, (RectTransform)enabledBox.transform,
            (RectTransform)multiplierSlider.transform, (RectTransform)secondsSlider.transform,
            boostPreview.rectTransform, note.rectTransform, actions };
        SelectBoost(false);
    }
    void BuildPage()
    {
        settingsTab = Field<Toggle>(window, "toggle_Setting");
        var root = Field<GameObject>(window, "obj_Setting").transform.parent;
        var template = Field<TMP_InputField>(Field<object>(window, "settingController"), "inputSteamStatus");
        if (!template) template = root.GetComponentsInChildren<TMP_InputField>(true).First(f => f.name == "InputField (TMP)");
        gameHotkeys = Field<Toggle>(Field<object>(window, "settingController"), "toggleHotkey");
        var controller=Field<object>(window,"settingController");
        sliderTemplate=Field<Slider>(controller,"sliderBMG").transform.Find("Slider");
        buttonTemplate=Field<Button>(controller,"btnCheckNow").transform;
        font=gameHotkeys.transform.Find("BGTitle/Title").GetComponent<TMP_Text>().font;
        page=Node(root,"Panel_Lovense",0,-20,496,561);
        page.gameObject.SetActive(false);
        var backing=Field<GameObject>(window,"obj_Setting").transform.Find("Item");
        Surface(backing,page,backing.GetComponent<Image>().color);
        enableBox = CheckRow("Enable Lovense", 247, EnabledOrWaiting, on =>
        {
            if (on) StartSession(false); else Off();
        });
        autoBox = CheckRow("Auto-connect on startup", -28, autoConnect, on =>
        {
            autoSetting.Value = autoConnect = on;
            if (!on && retrySession == generation) Off();
        });
        multiplayerBox = CheckRow("Multiplayer", -83, multiplayer, on =>
        {
            multiplayerSetting.Value = multiplayer = on;
        });
        allWaifusBox = CheckRow("All waifus", -138, allWaifus, on =>
        {
            allWaifusSetting.Value = allWaifus = on;
        });
        allWaifusBox.interactable = multiplayer;
        var address = Node(page,"Address",0,192,469,54);
        RowTitle(address,"IP / PORT",123);
        hostBox=InputBox(address,template,"Phone IP",3,194,phone,15);
        Label(address,":",110,0,14,22,Color.white,true);
        portBox=InputBox(address,template,"Port",168,94,port,5);
        hostBox.onValueChanged.AddListener(v=>phone=v);
        portBox.onValueChanged.AddListener(v=>port=v);
        tlsBox=CheckRow("Use HTTPS",137,secure,on=>{
            secure=on; port=secure?"30010":"20010"; portBox.text=port;
        });
        powerSlider=Range("Strength",82,1,20,level,out power);
        timeSlider=Range("Duration",27,8,80,duration/10,out length);
        powerSlider.onValueChanged.AddListener(v=>level=(int)v);
        timeSlider.onValueChanged.AddListener(v=>duration=(int)v*10);
        var actions = Node(page, "Actions", 0, -193, 459, 50);
        ActionButton(actions,"Boost",166,127,delegate { SelectBoost(true); });
        saveButton=ActionButton(actions,"Save",-180,99,delegate { SaveSettings(); });
        testButton=ActionButton(actions,"Test connection",-14,222,delegate {
            if (canPulse) TestPulse();
            else if (!armed && !EnabledOrWaiting) StartSession(true);
        });
        testLabel = testButton.GetComponentInChildren<TMP_Text>(true);
        message=Label(page,"Off",0,-235,458,16,Color.white,true);

        settingsRows = new[] {
            (RectTransform)enableBox.transform, address, (RectTransform)tlsBox.transform,
            (RectTransform)powerSlider.transform, (RectTransform)timeSlider.transform,
            (RectTransform)autoBox.transform, (RectTransform)multiplayerBox.transform,
            (RectTransform)allWaifusBox.transform, actions
        };
        BuildBoost();
        BuildShortcuts(controller);
        LayoutShortcuts(gameHotkeys.isOn);

        // Join the native group after the game's fixed-size visual list is initialized.
        var button = Node(settingsTab.transform.parent, "Item_Lovense", 0, 0, 58, 40);
        var bg=Instantiate(settingsTab.transform.Find("Background-Container-Medium"),button,false).GetComponent<Image>();
        bg.gameObject.SetActive(true);
        bg.raycastTarget=true;
        bg.color=new Color(.16f,.19f,.23f);
        var idleIcon=new Color(.51f,.55f,.60f);
        var selectedBG=Instantiate(settingsTab.transform.Find("Checked"),button,false);
        selectedBG.GetComponent<Image>().color=new Color(.27f,.39f,.66f);
        selectedBG.gameObject.SetActive(false);
        tab = button.gameObject.AddComponent<Toggle>();
        tab.targetGraphic = bg; tab.SetIsOnWithoutNotify(false);
        tab.group = settingsTab.group;
        var bars=new Image[5];
        int[] heights={9,19,28,16,8};
        for(int i=0;i<bars.Length;i++) {
            bars[i]=Paint(Node(button,"Pulse",(i-2)*6,0,4,heights[i]),idleIcon);
            bars[i].raycastTarget=false;
        }
        tab.onValueChanged.AddListener(selected =>
        {
            if (quit || !window || !page) return;
            if (selected)
            {

                foreach (string key in new[] { "Clothe", "ClothingSet", "Craft", "Gallery", "Setting", "Info", "Multiplayer" })
                {
                    var other = Field<GameObject>(window, "obj_" + key);
                    if (other) other.SetActive(false);
                }
            }
            selectedBG.gameObject.SetActive(selected);
            foreach(var bar in bars) bar.color=selected?Color.white:idleIcon;
            page.gameObject.SetActive(selected);

        });

        Logger.LogInfo("Lovense tab installed");
    }
    void RefreshPage()
    {
        if (failed) return;
        if (!tab)
        {
            if (Time.realtimeSinceStartup < nextSearch) return;
            nextSearch = Time.realtimeSinceStartup + 1;
            var type = AccessTools.TypeByName("SettingPanel");
            window = Resources.FindObjectsOfTypeAll(type).Cast<Component>().FirstOrDefault(c => c.gameObject.scene.isLoaded);
            if (!window || Time.realtimeSinceStartup < 2) return;
            try { BuildPage(); }
            catch (Exception ex)
            {
                failed = true; Logger.LogError(ex);
                if (page) Destroy(page.gameObject);
                if (tab) Destroy(tab.gameObject);
                return;
            }
        }
        if (!page.gameObject.activeInHierarchy) return;
        bool boosting = boost != null;
        message.text = boosting ? "Climax boost active" : status;
        if (boostPage)
        {
            multiplierLabel.text = "MULTIPLIER   " + multiplier + "x";
            secondsLabel.text = "DURATION   " + boostSeconds + " s";
            boostPreview.text = "Strength   " + level + " x " + multiplier + "   =   " + BoostStrength + " / 20"
                + (level * multiplier > 20 ? "  (max)" : "");
            multiplierSlider.interactable = secondsSlider.interactable = !boosting;
            testClimaxLabel.text = boosting ? "STOP BOOST" : "TEST CLIMAX";
            testClimax.interactable = boosting || (boostEnabled && armed && ready && !checking);
            if (!boosting && !armed && status == "Off") message.text = "Enable Lovense to test";
        }
        canPulse = armed && ready && !checking;
        testLabel.text = canPulse ? "TEST PULSE" : "TEST CONNECTION";
        testButton.interactable = !boosting && (canPulse || (!armed && !EnabledOrWaiting));
        LayoutShortcuts(gameHotkeys.isOn);
        power.text = "STRENGTH   " + level + "/20";
        length.text = "PULSE   " + duration + " ms";
        if(!boostPage && !secure && !armed && status=="Off") message.text="Off   /   Use HTTP only on trusted Wi-Fi.";
        enableBox.SetIsOnWithoutNotify(EnabledOrWaiting);
        enableBox.interactable = !checking;
        allWaifusBox.interactable = multiplayer;
        saveButton.interactable = !checking;
        tlsBox.interactable = hostBox.interactable = portBox.interactable =
            !armed && !EnabledOrWaiting;
    }
}
