using UnityEngine;
using UnityEngine.UI;
using BepInEx;
using System.Linq;
using System.Reflection;
[BepInPlugin("local.pulse.probe", "Layout", "1.0.2")]
public class Probe : BaseUnityPlugin
{
    int step;
    float next = 8;
    Component plugin;
    Toggle tab, other;
    GameObject page;
    void Update()
    {
        if (Time.realtimeSinceStartup < next) return;
        next += 1;
        try
        {
            if (step++ == 0)
            {
                plugin = Resources.FindObjectsOfTypeAll(typeof(BaseUnityPlugin)).Cast<Component>().First(c => c.GetType().Name == "BongoPulse");
                tab = (Toggle)Get("tab"); page = ((RectTransform)Get("page")).gameObject;
                other = (Toggle)Get("settingsTab");
                if ((bool)Get("armed")) { enabled = false; return; }
                var w = (Component)Get("window");
                w.GetType().GetMethod("Open", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(w, null);
                tab.isOn = true;
            }
            else if (step == 2)
            {
                foreach (var key in new[] { "enableBox", "autoBox", "multiplayerBox", "allWaifusBox" })
                {
                    var c = (Toggle)Get(key); Logger.LogInfo(key + " visible=" + c.isActiveAndEnabled + " on=" + c.isOn + " check alpha=" + c.graphic.canvasRenderer.GetColor().a);
                }
                Logger.LogInfo("Hotkey hints agree=" + (((Toggle)Get("gameHotkeys")).isOn == (((RectTransform)Get("shortcutPanel")).gameObject.activeSelf)));
                foreach(var text in page.GetComponentsInChildren<TMPro.TMP_Text>()) if(text.name=="Label") Logger.LogInfo(text.transform.parent.name+" "+text.fontSize+" "+text.rectTransform.rect.size+" overflow="+text.isTextOverflowing);
                foreach(var slider in page.GetComponentsInChildren<Slider>()) Logger.LogInfo(slider.name+" handle="+slider.handleRect.rect.size+" fill="+slider.fillRect.rect.size);
                Logger.LogInfo("Backing "+page.GetComponent<Image>().color);
                other.isOn = true;
            }
            else if (step == 3)
            {
                Logger.LogInfo("Switch back=" + (!tab.isOn && !page.activeInHierarchy && other.isOn));
                tab.isOn = true;
            }
            else
            {
                Logger.LogInfo("Return=" + page.activeInHierarchy);
                enabled = false;
            }
        }
        catch (System.Exception e) { Logger.LogError(e); enabled = false; }
    }
    object Get(string name) { return plugin.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(plugin); }
}
