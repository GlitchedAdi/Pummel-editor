using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SchummelPartie.module;
using SchummelPartie.setting.settings;
using UnityEngine;

// Minigame support list. "Implemented" means the code exists, compiles and loads.
// A live test is recorded below only after the assist was observed working in a real match.
public partial class PartyCameraFix {
    public class Assist {
        public Type Controller;
        public string Minigame, Name, Source;
        public Func<bool> IsEnabled;
        public bool HostOnly;
    }

    public class LiveTest {
        public string GameVersion, Date, Result;
    }

    // Key: "<controller type>/<assist name>". Add an entry only after observing the assist in a match.
    // HorseFighterController has no entry: no minigame in 1.14.1k uses it, so God Mode cannot run there.
    static readonly Dictionary<string,LiveTest> LiveTests=new Dictionary<string,LiveTest>{
        {"WinterMazeController/Route to nearest reachable key",new LiveTest{GameVersion="1.14.1k",Date="2026-12-19",
            Result="route drawn from the local player to a reachable key in a practice match with 3 bots"}},
        {"TanksController/Aim shots at visible opponents",new LiveTest{GameVersion="1.14.1k",Date="2026-12-19",
            Result="redirected a scripted shot toward a visible bot; not yet tried with real mouse aiming"}},
    };

    List<Assist> assists;

    static string Pretty(Type controller) {
        string name=controller.Name.EndsWith("Controller") ? controller.Name.Substring(0,controller.Name.Length-10) : controller.Name;
        return System.Text.RegularExpressions.Regex.Replace(name,"([a-z])([A-Z])","$1 $2");
    }

    List<Assist> Assists() {
        if(assists!=null) return assists;
        assists=new List<Assist>{
            new Assist{Controller=typeof(HorseFighterController),Name="God Mode (local player)",Source="Companion",IsEnabled=()=>horseProtection,HostOnly=true},
            new Assist{Controller=typeof(TanksController),Name="Aim shots at visible opponents",Source="Companion",IsEnabled=()=>tankAim,HostOnly=true},
            new Assist{Controller=typeof(WinterMazeController),Name="Route to nearest reachable key",Source="Companion",IsEnabled=()=>winterRoute},
        };
        foreach(var module in ModuleManager.GetModules<Minigame>()) {
            var type=module.GetType();
            while(type!=null && !(type.IsGenericType && type.GetGenericTypeDefinition()==typeof(ModuleMinigame<>))) type=type.BaseType;
            if(type==null) continue;
            var controller=type.GetGenericArguments()[0];
            var owner=module;
            var switches=SchummelPartie.setting.SettingManager.Get(module.Name).Where(s=>s is SettingSwitch && s.Name!="Enabled").ToList();
            if(switches.Count==0)
                assists.Add(new Assist{Controller=controller,Name=module.Description.TrimEnd('.'),Source="SchummelPartie: "+module.Name,IsEnabled=()=>owner.Enabled});
            foreach(var setting in switches) {
                var current=setting;
                assists.Add(new Assist{Controller=controller,Name=setting.Name,Source="SchummelPartie: "+module.Name,
                    IsEnabled=()=>owner.Enabled && (bool)current.GetValue(),HostOnly=setting.Name.Contains("Host Only")});
            }
        }
        foreach(var assist in assists) assist.Minigame=Pretty(assist.Controller);
        return assists;
    }

    static string Normalize(string text) {
        return new string((text??"").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
    }

    // The controller prefab of a minigame is named after its controller class (e.g. .../TanksController.prefab),
    // so match on that exact name. Scene names ("Tanks_Scene") are the fallback.
    static string ControllerKey(MinigameDefinition def) {
        string path=def.minigameControllerPfbPath;
        if(!string.IsNullOrEmpty(path)) {
            string file=Path.GetFileNameWithoutExtension(path.Replace('\\','/'));
            if(!string.IsNullOrEmpty(file)) return Normalize(file);
        }
        string scene=def.sceneName??"";
        if(scene.EndsWith("_Scene")) scene=scene.Substring(0,scene.Length-6);
        return Normalize(scene+"Controller");
    }

    List<Assist> AssistsFor(MinigameDefinition def) {
        string key=ControllerKey(def);
        return Assists().Where(a=>Normalize(a.Controller.Name)==key).ToList();
    }

    // Names of the installed minigames that use this controller; empty when the game has none.
    List<string> MinigamesUsing(Type controller) {
        var list=GameManager.GetMinigameList();
        if(list==null) return new List<string>();
        return list.Where(d=>d!=null && ControllerKey(d)==Normalize(controller.Name)).Select(MinigameName).ToList();
    }

    static LiveTest TestFor(Assist assist) {
        LiveTest test;
        return LiveTests.TryGetValue(assist.Controller.Name+"/"+assist.Name,out test) ? test : null;
    }

    Vector2 supportScroll;

    void DrawSupportList() {
        GUILayout.Label("Supported minigames",panelTitleSmall);
        GUILayout.Label("Running game version: "+Application.version+". \"Implemented\" means the assist compiles and loads. A live test is listed only after it was observed in a match.",panelHint);
        supportScroll=GUILayout.BeginScrollView(supportScroll,GUILayout.Height(240));
        foreach(var group in Assists().GroupBy(a=>a.Controller).OrderBy(g=>g.First().Minigame)) {
            var installed=MinigamesUsing(group.Key);
            string shown=string.Join(" / ",installed.ToArray());
            string internalName=group.First().Minigame;
            GUILayout.Label(installed.Count==0 ? internalName+"  (not in this game version)" : Normalize(shown)==Normalize(internalName) ? shown : shown+"  ("+internalName+")",panelToggle);
            if(installed.Count==0) Reason("No installed minigame uses "+group.Key.Name+", so these assists cannot run or be tested on "+Application.version+".");
            foreach(var assist in group) {
                var test=TestFor(assist);
                string tested=test==null ? "not live-tested" : "live-tested on "+test.GameVersion+" ("+test.Date+"): "+test.Result;
                string enabled=assist.IsEnabled() ? "ON" : "off";
                GUILayout.Label("   ["+enabled+"] "+assist.Name+(assist.HostOnly?" (host only)":"")+"\n        Implemented \u00b7 "+tested+" \u00b7 "+assist.Source,panelHint);
            }
        }
        GUILayout.EndScrollView();
    }
}
