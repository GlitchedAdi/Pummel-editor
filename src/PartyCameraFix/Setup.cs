using System.Collections.Generic;
using System.Linq;
using SchummelPartie.module;
using SchummelPartie.module.modules;
using UnityEngine;

// First-run setup and the Settings tab (presets, setup again).
public partial class PartyCameraFix {
    bool setupOpen, setupDraftReady;
    string setupPreset;
    bool draftHorse, draftTank, draftWinter, draftMinigameTools, draftDebug, draftSpeed;
    string newPresetName="", renameText="", renameFor;
    float setupShownAt=-1;
    Vector2 setupScroll;

    static IEnumerable<Module> MinigameModules() {return ModuleManager.Modules.Where(m=>m is Minigame);}
    static Module FindModule<T>() {return ModuleManager.Modules.Find(m=>m is T);}

    static bool ValueOn(Dictionary<string,string> values,string key,bool fallback) {
        string value;
        return values!=null && values.TryGetValue(key,out value) ? value=="True" : fallback;
    }

    void LoadDraft(Dictionary<string,string> values) {
        draftHorse=ValueOn(values,"Companion/Horse Fighter God Mode",horseProtection);
        draftTank=ValueOn(values,"Companion/Tanks Aim Assist",tankAim);
        draftWinter=ValueOn(values,"Companion/Winter Maze Route",winterRoute);
        draftMinigameTools=MinigameModules().Any(m=>ValueOn(values,m.Name+"/Enabled",m.Enabled));
        var debug=FindModule<ModuleDebug>();
        draftDebug=debug!=null && ValueOn(values,debug.Name+"/Enabled",debug.Enabled);
        var speed=FindModule<ModuleSpeed>();
        draftSpeed=speed!=null && ValueOn(values,speed.Name+"/Enabled",speed.Enabled);
    }

    void OpenSetup() {
        setupOpen=true; setupDraftReady=false; panelOpen=false;
    }

    void FinishSetup() {
        string preset=setupPreset;
        var values=new Dictionary<string,string>(PresetValues(preset) ?? Capture());
        values["Companion/Horse Fighter God Mode"]=Format(draftHorse);
        values["Companion/Tanks Aim Assist"]=Format(draftTank);
        values["Companion/Winter Maze Route"]=Format(draftWinter);
        foreach(var module in MinigameModules()) values[module.Name+"/Enabled"]=Format(draftMinigameTools);
        var debug=FindModule<ModuleDebug>(); if(debug!=null) values[debug.Name+"/Enabled"]=Format(draftDebug);
        var speed=FindModule<ModuleSpeed>(); if(speed!=null) values[speed.Name+"/Enabled"]=Format(draftSpeed);
        ApplyValues(values);
        state.SelectedPreset=preset;
        if(IsBuiltIn(preset) && IsModified()) {
            // Keep the built-in preset unchanged and store the user's choices in their own preset.
            var mine=FindCustom("My Setup");
            if(mine==null) {mine=new CompanionPreset{Name=UniqueName("My Setup")}; state.CustomPresets.Add(mine);}
            state.SelectedPreset=mine.Name;
        }
        state.SetupDone=true;
        setupOpen=false;
        PersistNow();
        Note("Setup saved. Preset: "+state.SelectedPreset,Feedback.Success);
    }

    void SkipSetup() {
        state.SetupDone=true;
        setupOpen=false;
        SaveState();
        Note("Setup closed. Nothing was changed",Feedback.Info);
    }

    void DrawSetup() {
        if(!setupOpen || state==null) return;
        // Wait for the main menu so clicks meant for the game's splash screen never land on this screen.
        if(!GameManager.MainMenuLoaded && !GameManager.Board) {setupShownAt=-1; return;}
        if(setupShownAt<0) setupShownAt=Time.unscaledTime;
        if(!setupDraftReady) {
            setupPreset=string.IsNullOrEmpty(state.SelectedPreset) ? NormalPlay : state.SelectedPreset;
            LoadDraft(Capture());
            setupDraftReady=true;
        }
        PreparePanelStyles();
        var bounds=new Rect(Screen.width/2-280,Mathf.Max(20,Screen.height/2-330),560,Mathf.Min(660,Screen.height-40));
        Color original=GUI.color;
        GUI.color=new Color(0,0,0,0.55f); GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        GUI.color=new Color(0.055f,0.085f,0.125f,0.99f); GUI.DrawTexture(bounds,Texture2D.whiteTexture);
        GUI.color=new Color(0.31f,0.78f,0.89f); GUI.DrawTexture(new Rect(bounds.x,bounds.y,bounds.width,3),Texture2D.whiteTexture);
        GUI.color=original;
        GUILayout.BeginArea(new Rect(bounds.x+18,bounds.y+14,bounds.width-36,bounds.height-28));
        GUILayout.Label("SchummelPartie setup",panelTitle);
        setupScroll=GUILayout.BeginScrollView(setupScroll);
        if(state.MigratedFrom=="settings.json")
            GUILayout.Label("Your existing settings were kept and saved as the preset \"My Settings\". Closing this screen without saving changes nothing.",panelHint);
        GUILayout.Label("1. Choose a preset",panelTitleSmall);
        var names=BuiltInPresets.Concat(state.CustomPresets.Select(p=>p.Name)).ToList();
        foreach(var name in names) {
            if(GUILayout.Toggle(setupPreset==name,(setupPreset==name?"> ":"")+name+(name==NormalPlay?"  - mod tools off":name==BoardTesting?"  - board tools, debug on":name==MinigamePractice?"  - minigame assists on":"  - custom"),"Button") && setupPreset!=name) {
                setupPreset=name;
                LoadDraft(PresetValues(name));
            }
        }
        GUILayout.Space(8);
        GUILayout.Label("2. Assists that start enabled",panelTitleSmall);
        draftHorse=GUILayout.Toggle(draftHorse,"Horse Fighter: God Mode for your player (host only)",panelToggle);
        draftTank=GUILayout.Toggle(draftTank,"Tanks: aim shots at visible opponents (host only)",panelToggle);
        draftWinter=GUILayout.Toggle(draftWinter,"Winter Maze: route to the nearest reachable key",panelToggle);
        draftMinigameTools=GUILayout.Toggle(draftMinigameTools,"SchummelPartie minigame tools (per-minigame switches in the Minigame tab)",panelToggle);
        draftDebug=GUILayout.Toggle(draftDebug,"Debug mode (host: Shift+E ends the current minigame)",panelToggle);
        draftSpeed=GUILayout.Toggle(draftSpeed,"Speed override (off by default: movement can feel slippery)",panelToggle);
        GUILayout.Space(8);
        GUILayout.Label("3. Reopening the menu",panelTitleSmall);
        GUILayout.Label("Click \"Open Mod Controls\" in the upper-right corner at any time. Run this setup again from that menu: Settings > Run setup again. The original SchummelPartie window still opens with Insert or Right Shift.",panelHint);
        GUILayout.EndScrollView();
        bool ready=Time.unscaledTime>setupShownAt+1f;
        bool wasEnabled=GUI.enabled;
        GUI.enabled=wasEnabled && ready;
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("Save and close",panelButton) && ready) FinishSetup();
        if(GUILayout.Button("Close without changes",panelButton) && ready) SkipSetup();
        GUILayout.EndHorizontal();
        GUI.enabled=wasEnabled;
        GUILayout.EndArea();
    }

    void DrawSettings() {
        if(state==null) {Reason("Loading..."); return;}
        bool modified=IsModified();
        string selected=string.IsNullOrEmpty(state.SelectedPreset) ? "none" : state.SelectedPreset;
        GUILayout.Label("Preset: "+selected+(modified && IsBuiltIn(selected)?" (changed since selected)":""),panelTitleSmall);
        GUILayout.Label("Switching presets only changes switches and sliders. It never gives items, teleports or unlocks cosmetics. Changes to a custom preset are saved automatically.",panelHint);
        foreach(var name in BuiltInPresets)
            if(GUILayout.Toggle(state.SelectedPreset==name,(state.SelectedPreset==name?"> ":"")+name+"  (built-in)"+(state.SelectedPreset==name?"  - selected":""),"Button") && state.SelectedPreset!=name) SwitchPreset(name);
        CompanionPreset selectedCustom=null;
        foreach(var preset in state.CustomPresets.ToList()) {
            if(GUILayout.Toggle(state.SelectedPreset==preset.Name,state.SelectedPreset==preset.Name?"> "+preset.Name+"  - selected":preset.Name,"Button") && state.SelectedPreset!=preset.Name) SwitchPreset(preset.Name);
            if(state.SelectedPreset==preset.Name) selectedCustom=preset;
        }
        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        newPresetName=GUILayout.TextField(newPresetName??"",GUILayout.Width(230));
        if(GUILayout.Button("Save current as new preset")) {CreatePreset(newPresetName.Length>0?newPresetName:"Custom"); newPresetName="";}
        GUILayout.EndHorizontal();
        if(selectedCustom!=null) {
            GUILayout.BeginHorizontal();
            if(renameFor!=selectedCustom.Name) {renameText=selectedCustom.Name; renameFor=selectedCustom.Name;}
            renameText=GUILayout.TextField(renameText,GUILayout.Width(230));
            if(GUILayout.Button("Rename") && RenamePreset(selectedCustom,renameText)) renameFor=selectedCustom.Name;
            if(GUILayout.Button("Delete")) DeletePreset(selectedCustom);
            GUILayout.EndHorizontal();
        } else Reason("Rename and delete: select a custom preset");
        GUILayout.Space(10);
        if(GUILayout.Button("Run setup again",panelButton)) OpenSetup();
        if(GUILayout.Button("Open / close original SchummelPartie settings") && ModuleGUI.Instance!=null) ModuleGUI.Instance.Toggle();
        GUILayout.Space(6);
        GUILayout.Label("Recent actions",panelTitleSmall);
        foreach(var line in history) GUILayout.Label(line,panelHint);
    }
}
