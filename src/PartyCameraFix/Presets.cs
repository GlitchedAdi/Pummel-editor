using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using SchummelPartie.module;
using SchummelPartie.module.modules;
using SchummelPartie.setting;
using SchummelPartie.setting.settings;
using UnityEngine;

// Saved companion state and presets. A preset is only a set of switch and slider values:
// applying one never gives items, teleports, unlocks cosmetics or runs any other one-time action.
public class CompanionPreset {
    public string Name;
    public Dictionary<string,string> Values=new Dictionary<string,string>();
}

public class CompanionState {
    public int Version=1;
    public bool SetupDone;
    public string SelectedPreset="";
    public bool HorseGodMode=true, TankAim=true, WinterRoute=true, QuietItems=true;
    public List<CompanionPreset> CustomPresets=new List<CompanionPreset>();
    public List<string> FavoriteItems=new List<string>();
    public int PracticeMinigameId=-1, PracticeBots=3, PracticeDifficulty=1;
    public bool PracticeAutoStart=true;
    public string MigratedFrom;
}

public partial class PartyCameraFix {
    public const string NormalPlay="Normal Play", BoardTesting="Board Testing", MinigamePractice="Minigame Practice";
    static readonly string[] BuiltInPresets={NormalPlay,BoardTesting,MinigamePractice};
    const string GuiContainer="Graphical User Interface";
    static readonly string StateDirectory=Path.Combine("UserData","SchummelPartie");
    static readonly string StatePath=Path.Combine(StateDirectory,"companion.json");

    CompanionState state;
    Dictionary<string,string> savedSnapshot;
    float nextPersistCheck;

    static bool IsBuiltIn(string name) {return Array.IndexOf(BuiltInPresets,name)>=0;}

    // Waits for SchummelPartie to finish loading its own settings.json, then loads or migrates companion.json.
    bool EnsureState() {
        if(state!=null) return true;
        if(ModuleManager.Modules.Count==0 || ModuleGUI.Instance==null) return false;
        bool fresh=!File.Exists(StatePath);
        if(!fresh) {
            try {state=JsonConvert.DeserializeObject<CompanionState>(File.ReadAllText(StatePath));}
            catch(Exception e) {
                LoggerInstance.Warning("companion.json could not be read, keeping a copy: "+e.Message);
                try {File.Copy(StatePath,StatePath+".unreadable",true);} catch {}
            }
        }
        if(state==null) {
            // First launch of this version. Keep every choice the user already saved by turning the
            // current values (settings.json + the old always-on assists) into a custom preset.
            state=new CompanionState();
            state.MigratedFrom=File.Exists("settings.json") ? "settings.json" : "defaults";
            var mine=new CompanionPreset{Name="My Settings"};
            mine.Values=Capture();
            state.CustomPresets.Add(mine);
            state.SelectedPreset=mine.Name;
            LoggerInstance.Msg("Created companion.json from "+state.MigratedFrom+"; selected preset 'My Settings'.");
        }
        if(state.CustomPresets==null) state.CustomPresets=new List<CompanionPreset>();
        if(state.FavoriteItems==null) state.FavoriteItems=new List<string>();
        horseProtection=state.HorseGodMode; tankAim=state.TankAim; winterRoute=state.WinterRoute; quietItems=state.QuietItems;
        if(!IsBuiltIn(state.SelectedPreset) && FindCustom(state.SelectedPreset)==null) state.SelectedPreset="";
        savedSnapshot=Capture();
        SaveState();
        setupOpen=!state.SetupDone;
        return true;
    }

    CompanionPreset FindCustom(string name) {
        return state.CustomPresets.Find(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase));
    }

    static string Format(object value) {
        return value is float f ? f.ToString("R",CultureInfo.InvariantCulture) : Convert.ToString(value,CultureInfo.InvariantCulture);
    }

    // Every persistent value a preset can hold, keyed "Container/Name".
    Dictionary<string,string> Capture() {
        var values=new Dictionary<string,string>();
        foreach(var setting in SettingManager.Settings)
            if(setting.Container!=GuiContainer) values[setting.Container+"/"+setting.Name]=Format(setting.GetValue());
        values["Companion/Horse Fighter God Mode"]=Format(horseProtection);
        values["Companion/Tanks Aim Assist"]=Format(tankAim);
        values["Companion/Winter Maze Route"]=Format(winterRoute);
        values["Companion/Hide Item Popup"]=Format(quietItems);
        return values;
    }

    Dictionary<string,string> PresetValues(string name) {
        var custom=FindCustom(name);
        if(custom!=null) return custom.Values;
        if(!IsBuiltIn(name)) return null;
        // Built-in presets set which tools are on. Sub-switches and sliders keep their current values.
        var values=new Dictionary<string,string>();
        bool practice=name==MinigamePractice, board=name==BoardTesting;
        foreach(var module in ModuleManager.Modules) {
            if(module is ModuleGUI) continue;
            bool on=false;
            if(module is Minigame) on=practice;
            else if(module is ModuleDebug) on=practice || board;
            values[module.Name+"/Enabled"]=Format(on);
        }
        values["Companion/Horse Fighter God Mode"]=Format(practice);
        values["Companion/Tanks Aim Assist"]=Format(practice);
        values["Companion/Winter Maze Route"]=Format(practice);
        if(board) values["Companion/Hide Item Popup"]=Format(true);
        return values;
    }

    // Applies values only. Returns the number of values that changed.
    int ApplyValues(Dictionary<string,string> values) {
        int changed=0;
        foreach(var pair in values) {
            int slash=pair.Key.IndexOf('/');
            if(slash<0) continue;
            string container=pair.Key.Substring(0,slash), name=pair.Key.Substring(slash+1);
            if(container=="Companion") {
                bool on=pair.Value=="True";
                switch(name) {
                    case "Horse Fighter God Mode": if(horseProtection!=on){horseProtection=on;changed++;} break;
                    case "Tanks Aim Assist": if(tankAim!=on){tankAim=on;changed++;} break;
                    case "Winter Maze Route": if(winterRoute!=on){winterRoute=on;changed++;} break;
                    case "Hide Item Popup": if(quietItems!=on){quietItems=on;changed++;} break;
                }
                continue;
            }
            if(container==GuiContainer) continue;
            var setting=SettingManager.Get(container,name);
            if(setting==null) continue;
            object current=setting.GetValue();
            if(Format(current)==pair.Value) continue;
            object next;
            try {next=Convert.ChangeType(pair.Value,current.GetType(),CultureInfo.InvariantCulture);}
            catch {continue;}
            setting.SetValue(next);
            if(setting is SettingSwitch toggle && toggle.toggle!=null) toggle.toggle.Value=(bool)next;
            changed++;
        }
        return changed;
    }

    bool SwitchPreset(string name) {
        var values=PresetValues(name);
        if(values==null) {Note("Preset not found: "+name,Feedback.Error); return false;}
        int changed=ApplyValues(values);
        state.SelectedPreset=name;
        PersistNow();
        Note("Switched to "+name+" ("+changed+" setting"+(changed==1?"":"s")+" changed)",Feedback.Success);
        return true;
    }

    bool IsModified() {
        if(string.IsNullOrEmpty(state.SelectedPreset)) return true;
        var values=PresetValues(state.SelectedPreset);
        if(values==null) return true;
        var current=Capture();
        foreach(var pair in values) {
            string now;
            if(current.TryGetValue(pair.Key,out now) && now!=pair.Value) return true;
        }
        return false;
    }

    string UniqueName(string wanted) {
        wanted=(wanted??"").Trim();
        if(wanted.Length==0) wanted="Preset";
        string name=wanted;
        for(int i=2;IsBuiltIn(name) || FindCustom(name)!=null;i++) name=wanted+" "+i;
        return name;
    }

    CompanionPreset CreatePreset(string wanted) {
        var preset=new CompanionPreset{Name=UniqueName(wanted),Values=Capture()};
        state.CustomPresets.Add(preset);
        state.SelectedPreset=preset.Name;
        PersistNow();
        Note("Saved current settings as "+preset.Name,Feedback.Success);
        return preset;
    }

    bool RenamePreset(CompanionPreset preset,string wanted) {
        wanted=(wanted??"").Trim();
        if(wanted.Length==0) {Note("Type a name first",Feedback.Error); return false;}
        if(IsBuiltIn(wanted) || (FindCustom(wanted)!=null && FindCustom(wanted)!=preset)) {Note("A preset named "+wanted+" already exists",Feedback.Error); return false;}
        bool selected=state.SelectedPreset==preset.Name;
        string old=preset.Name;
        preset.Name=wanted;
        if(selected) state.SelectedPreset=wanted;
        PersistNow();
        Note("Renamed "+old+" to "+wanted,Feedback.Success);
        return true;
    }

    void DeletePreset(CompanionPreset preset) {
        state.CustomPresets.Remove(preset);
        if(state.SelectedPreset==preset.Name) state.SelectedPreset="";
        PersistNow();
        Note("Deleted preset "+preset.Name+" (current settings kept)",Feedback.Success);
    }

    // Runs once a second: keeps the selected custom preset in step with the live values and
    // writes settings.json / companion.json when something changed, so a crash loses nothing.
    void PersistIfChanged() {
        if(state==null || Time.unscaledTime<nextPersistCheck) return;
        nextPersistCheck=Time.unscaledTime+1f;
        var current=Capture();
        if(savedSnapshot!=null && current.Count==savedSnapshot.Count && !current.Any(p=>{string v; return !savedSnapshot.TryGetValue(p.Key,out v) || v!=p.Value;})) return;
        PersistNow(current);
    }

    void PersistNow(Dictionary<string,string> current=null) {
        current=current??Capture();
        var custom=FindCustom(state.SelectedPreset);
        if(custom!=null) custom.Values=new Dictionary<string,string>(current);
        try {SettingManager.SaveSettings();}
        catch(Exception e) {LoggerInstance.Warning("Could not save settings.json: "+e.Message);}
        savedSnapshot=current;
        SaveState();
    }

    void SaveState() {
        if(state==null) return;
        state.HorseGodMode=horseProtection; state.TankAim=tankAim; state.WinterRoute=winterRoute; state.QuietItems=quietItems;
        try {
            Directory.CreateDirectory(StateDirectory);
            string temp=StatePath+".tmp";
            File.WriteAllText(temp,JsonConvert.SerializeObject(state,Formatting.Indented));
            if(File.Exists(StatePath)) File.Delete(StatePath);
            File.Move(temp,StatePath);
        } catch(Exception e) {LoggerInstance.Warning("Could not save companion.json: "+e.Message);}
    }
}
