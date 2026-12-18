using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Offline practice: uses the game's own local lobby and "Minigames Only" mode.
// The chosen minigame is returned whenever the game picks the next minigame, so every round replays it,
// and the series length is lifted until the player chooses to finish.
public partial class PartyCameraFix {
    enum PracticeStep {Idle,Hosting,Configuring,AddingBots,Starting}
    static bool practiceArmed, practiceFinishing;
    static MinigameDefinition practiceMinigame;
    PracticeStep practiceStep;
    float practiceStepTime, practiceStepDeadline;
    string minigameSearch="";
    Vector2 minigameScroll;
    bool practiceSawBoard;
    static readonly string[] Difficulties={"Easy","Normal","Hard"};
    static readonly System.Reflection.FieldInfo uiLocalField=HarmonyLib.AccessTools.Field(typeof(UIController),"local");
    static readonly System.Reflection.FieldInfo boardStateField=HarmonyLib.AccessTools.Field(typeof(GameBoardController),"curBoardState");

    static bool PracticeLive() {
        return practiceArmed && practiceMinigame!=null && ZP.Net.NetSystem.IsServer
            && GameManager.partyGameMode==PartyGameMode.MinigamesOnly && NoRemotePlayers();
    }

    static bool NoRemotePlayers() {
        try {var remote=GameManager.GetRemotePlayers(); return remote==null || remote.Count==0;} catch {return false;}
    }

    [HarmonyLib.HarmonyPatch(typeof(GameManager),"GetRandomMinigame")]
    public static class PracticePick {
        public static bool Prefix(ref MinigameDefinition __result) {
            if(!PracticeLive()) return true;
            __result=practiceMinigame;
            return false;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(GameManager),"MinigameModeCount",HarmonyLib.MethodType.Getter)]
    public static class PracticeLength {
        public static void Postfix(ref int __result) {
            var board=GameManager.Board;
            if(!PracticeLive() || !board || !board.IsInitialized) return;
            __result=practiceFinishing ? 0 : 999;
        }
    }

    List<MinigameDefinition> AllMinigames() {
        var list=GameManager.GetMinigameList();
        return list==null ? new List<MinigameDefinition>() : list.Where(m=>m!=null).OrderBy(MinigameName).ToList();
    }

    static string MinigameName(MinigameDefinition def) {
        string name=null;
        try {name=def.GetName();} catch {}
        return string.IsNullOrEmpty(name) ? def.minigameName : name;
    }

    MinigameDefinition SelectedPracticeMinigame() {
        if(state==null || state.PracticeMinigameId<0) return null;
        try {return GameManager.GetMinigameById((ulong)state.PracticeMinigameId);} catch {return null;}
    }

    static int LobbySlotCount() {return Mathf.Clamp(GameManager.LobbyMaxPlayers,1,8);}

    static void CountSlots(MultiplayerLobbyController lobby,out int humans,out int bots) {
        humans=0; bots=0;
        for(int i=0;i<LobbySlotCount();i++) {
            if(!lobby.SlotStatus(i)) continue;
            if(lobby.SlotIsAI(i)) bots++; else humans++;
        }
    }

    static bool InLocalLobby(out string reason) {
        var lobby=GameManager.LobbyController;
        reason=null;
        if(!lobby || !lobby.isActiveAndEnabled) {reason="No lobby open"; return false;}
        if(!ZP.Net.NetSystem.IsServer) {reason="Host only"; return false;}
        var ui=GameManager.MainMenuUIController;
        if(ui && uiLocalField!=null && !(bool)uiLocalField.GetValue(ui)) {reason="Practice is local only. Use Local Game, not an online lobby"; return false;}
        if(!NoRemotePlayers()) {reason="Practice is local only. Remote players are connected"; return false;}
        return true;
    }

    string PracticeStartBlocker(MinigameDefinition def) {
        if(def==null) return "Pick a minigame first";
        if(practiceStep!=PracticeStep.Idle) return "Practice is already starting";
        int total=1+state.PracticeBots;
        if(total<def.minPlayers) return MinigameName(def)+" needs at least "+def.minPlayers+" players. Add bots";
        if(total>def.maxPlayers) return MinigameName(def)+" allows at most "+def.maxPlayers+" players. Remove bots";
        if(GameManager.Board) return "Finish or leave the current match first";
        return null;
    }

    void BeginPractice(bool useOpenLobby) {
        practiceStep=useOpenLobby ? PracticeStep.Configuring : PracticeStep.Hosting;
        practiceStepTime=Time.unscaledTime+(useOpenLobby?0.2f:0.5f);
        practiceStepDeadline=Time.unscaledTime+25f;
        practiceFinishing=false;
        if(!useOpenLobby) {
            var ui=GameManager.MainMenuUIController;
            ui.DoButtonEvent(MainMenuButtonEventType.GoSingleplayerWindow);
            Note("Opening a local game...",Feedback.Info);
        } else Note("Setting up this lobby for practice...",Feedback.Info);
    }

    void CancelPractice(string why) {
        practiceStep=PracticeStep.Idle;
        practiceArmed=false;
        Note(why,Feedback.Error);
    }

    void UpdatePractice() {
        var board=GameManager.Board;
        if(board) practiceSawBoard=true;
        else if(practiceSawBoard) {
            practiceSawBoard=false;
            if(practiceArmed) {practiceArmed=false; practiceFinishing=false; Note("Practice match closed",Feedback.Info);}
        }
        if(practiceArmed && board && !NoRemotePlayers()) {practiceArmed=false; Note("Practice stopped: a remote player joined",Feedback.Error);}
        AutoStartRound();
        if(practiceStep==PracticeStep.Idle || Time.unscaledTime<practiceStepTime) return;
        if(Time.unscaledTime>practiceStepDeadline) {CancelPractice("Practice setup timed out. Open a Local Game and press Use this lobby"); return;}
        var lobby=GameManager.LobbyController;
        var def=SelectedPracticeMinigame();
        if(def==null) {CancelPractice("Pick a minigame first"); return;}
        string reason;
        switch(practiceStep) {
        case PracticeStep.Hosting:
            if(!lobby || !ZP.Net.NetSystem.IsServer) {practiceStepTime=Time.unscaledTime+0.25f; return;}
            practiceStep=PracticeStep.Configuring; practiceStepTime=Time.unscaledTime+1.5f;
            return;
        case PracticeStep.Configuring:
            if(!InLocalLobby(out reason)) {CancelPractice("Practice not started: "+reason); return;}
            int humans,bots;
            CountSlots(lobby,out humans,out bots);
            if(humans==0) {GameManager.RequestLobbySlot(0,null,0); practiceStepTime=Time.unscaledTime+0.75f; return;}
            if(lobby.GetLobbyOption(LobbyOption.GameMode)!=(ulong)PartyGameMode.MinigamesOnly)
                lobby.SetLobbyOption(LobbyOption.GameMode,(ulong)PartyGameMode.MinigamesOnly);
            practiceStep=PracticeStep.AddingBots; practiceStepTime=Time.unscaledTime+0.4f;
            return;
        case PracticeStep.AddingBots:
            if(!InLocalLobby(out reason)) {CancelPractice("Practice not started: "+reason); return;}
            CountSlots(lobby,out humans,out bots);
            if(bots<state.PracticeBots && !lobby.SlotsFull()) {lobby.AddAI(); practiceStepTime=Time.unscaledTime+0.4f; return;}
            for(int i=0;i<LobbySlotCount();i++)
                if(lobby.SlotStatus(i) && lobby.SlotIsAI(i) && (int)lobby.BotDifficulty(i)!=state.PracticeDifficulty)
                    lobby.SetSlotBotDifficulty((short)i,(byte)state.PracticeDifficulty);
            practiceStep=PracticeStep.Starting; practiceStepTime=Time.unscaledTime+0.6f;
            return;
        case PracticeStep.Starting:
            if(!InLocalLobby(out reason)) {CancelPractice("Practice not started: "+reason); return;}
            CountSlots(lobby,out humans,out bots);
            int total=humans+bots;
            if(GameManager.partyGameMode!=PartyGameMode.MinigamesOnly) {CancelPractice("The lobby did not switch to Minigames Only. Set Game Mode there and press Use this lobby"); return;}
            if(total<def.minPlayers || total>def.maxPlayers) {CancelPractice(MinigameName(def)+" needs "+def.minPlayers+"-"+def.maxPlayers+" players; the lobby has "+total); return;}
            practiceMinigame=def; practiceArmed=true; practiceFinishing=false;
            practiceStep=PracticeStep.Idle;
            lobby.BeginCountdown();
            string name=MinigameName(def);
            Confirm("Starting practice: "+name+" with "+bots+" bot"+(bots==1?"":"s")+"...",
                ()=>GameManager.Minigame && GameManager.CurrentMinigameDef==def,
                "Practice started: "+name,
                "Practice match did not reach "+name+" yet. Check the lobby countdown",60f);
            return;
        }
    }

    // Presses the game's own host "Force Start" on the minigame intro once every client has loaded.
    MinigameController autoStarted;
    float autoStartAt;
    void AutoStartRound() {
        var game=GameManager.Minigame;
        if(!game || game==autoStarted || state==null || !state.PracticeAutoStart || !PracticeLive() || game.Playable) {if(!game) autoStartAt=0; return;}
        if(!game.AllClientsLoaded()) return;
        var screen=UnityEngine.Object.FindObjectOfType<MinigameLoadingScreen>();
        if(!screen || !screen.isActiveAndEnabled) return;
        if(autoStartAt==0) {autoStartAt=Time.unscaledTime+1.5f; return;}
        if(Time.unscaledTime<autoStartAt) return;
        autoStarted=game; autoStartAt=0;
        screen.DoButtonEvent(MinigameLoadingScreenButtonEvent.ForceStart);
        LoggerInstance.Msg("Practice round "+(GameManager.Board?GameManager.Board.CurTurnNum:0)+": "+(GameManager.CurrentMinigameDef?MinigameName(GameManager.CurrentMinigameDef):"?")+" - pressed Start on the minigame intro");
    }

    GameBoardState BoardState(GameBoardController board) {
        return boardStateField==null ? GameBoardState.Loading : (GameBoardState)boardStateField.GetValue(board);
    }

    void DrawMinigamePicker(MinigameDefinition selected) {
        GUILayout.BeginHorizontal();
        GUILayout.Label("Search",GUILayout.Width(52));
        minigameSearch=GUILayout.TextField(minigameSearch??"");
        GUILayout.EndHorizontal();
        minigameScroll=GUILayout.BeginScrollView(minigameScroll,GUILayout.Height(190));
        foreach(var def in AllMinigames()) {
            string name=MinigameName(def);
            if(minigameSearch.Length>0 && name.IndexOf(minigameSearch,StringComparison.OrdinalIgnoreCase)<0) continue;
            int assists=AssistsFor(def).Count;
            string label=name+"   ("+def.minPlayers+"-"+def.maxPlayers+" players"+(assists>0?", "+assists+" assist"+(assists==1?"":"s"):"")+")";
            if(GUILayout.Toggle(def==selected,label,"Button") && def!=selected) {
                state.PracticeMinigameId=(int)def.MinigameID;
                SaveState();
                if(PracticeLive()) {practiceMinigame=def; Note("Next practice round: "+name,Feedback.Info);}
            }
        }
        GUILayout.EndScrollView();
    }

    void DrawPractice() {
        if(state==null) {Reason("Loading..."); return;}
        var selected=SelectedPracticeMinigame();
        var board=GameManager.Board;
        GUILayout.Label("Pick a minigame, then start it with bots. Every round replays it until you finish. Local games only.",panelHint);
        DrawMinigamePicker(selected);
        GUILayout.Label(selected!=null ? "Selected: "+MinigameName(selected) : "No minigame selected",panelHint);
        if(selected!=null) {
            var assists=AssistsFor(selected);
            if(assists.Count>0) GUILayout.Label("Assists: "+string.Join(", ",assists.Select(a=>a.Name+(a.IsEnabled()?" (on)":" (off)")).ToArray()),panelHint);
        }

        if(board && practiceArmed) {
            DrawPracticeMatch(board,selected);
            return;
        }
        GUILayout.Space(6);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Bots",GUILayout.Width(40));
        int bots=GUILayout.SelectionGrid(Mathf.Clamp(state.PracticeBots,1,7)-1,new[]{"1","2","3","4","5","6","7"},7)+1;
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Level",GUILayout.Width(40));
        int difficulty=GUILayout.SelectionGrid(Mathf.Clamp(state.PracticeDifficulty,0,2),Difficulties,3);
        GUILayout.EndHorizontal();
        bool autoStart=GUILayout.Toggle(state.PracticeAutoStart,"Start each round automatically (skips the intro screen)",panelToggle);
        if(bots!=state.PracticeBots || difficulty!=state.PracticeDifficulty || autoStart!=state.PracticeAutoStart) {state.PracticeBots=bots; state.PracticeDifficulty=difficulty; state.PracticeAutoStart=autoStart; SaveState();}

        if(practiceStep!=PracticeStep.Idle) {
            Reason("Setting up practice...");
            if(GUILayout.Button("Cancel setup")) CancelPractice("Practice setup cancelled");
            return;
        }
        string blocked=PracticeStartBlocker(selected);
        var lobby=GameManager.LobbyController;
        if(board) {
            Reason("Practice runs in its own local match. Finish or leave the current match first.");
        } else if(lobby && lobby.isActiveAndEnabled) {
            string lobbyReason;
            if(!InLocalLobby(out lobbyReason)) blocked=blocked??lobbyReason;
            if(Act("Use this lobby: Minigames Only + "+state.PracticeBots+" bots, then start",blocked,GUILayout.Height(36))) BeginPractice(true);
            Reason("Bots already in the lobby are kept. Remove extra bots in the lobby if you want fewer.");
        } else {
            var ui=GameManager.MainMenuUIController;
            if(!ui || !GameManager.MainMenuLoaded) blocked=blocked??"Wait for the main menu";
            if(Act("Start practice with "+state.PracticeBots+" bot"+(state.PracticeBots==1?"":"s"),blocked,GUILayout.Height(36))) BeginPractice(false);
        }
    }

    void DrawPracticeMatch(GameBoardController board,MinigameDefinition selected) {
        var game=GameManager.Minigame;
        string current=practiceMinigame!=null ? MinigameName(practiceMinigame) : "?";
        GUILayout.Space(6);
        bool autoStart=GUILayout.Toggle(state.PracticeAutoStart,"Start each round automatically",panelToggle);
        if(autoStart!=state.PracticeAutoStart) {state.PracticeAutoStart=autoStart; SaveState();}
        GUILayout.Label("Practicing "+current+(practiceFinishing?" (finishing after this round)":"")+" - round "+board.CurTurnNum,panelTitleSmall);
        if(!PracticeLive()) Reason("Practice is paused: this match is not a local Minigames Only match.");
        string notPlaying=!game ? "Wait for the minigame to load" : !game.Playable ? "Wait for the round to start" : null;
        if(Act("Replay now (ends this round, next round is "+(selected!=null?MinigameName(selected):current)+")",notPlaying ?? (practiceFinishing?"Practice is finishing":null),GUILayout.Height(34))) {
            var round=game;
            round.EndRound(1f,1f,true);
            Confirm("Ending this round...",()=>!round || !round.Playable,"Round ended. The next round loads "+(selected!=null?MinigameName(selected):current),"The round did not end",6f);
        }
        var between=UnityEngine.Object.FindObjectOfType<MinigameOnlySceneController>();
        bool waiting=!game && between && between.isActiveAndEnabled && BoardState(board)==GameBoardState.MinigamesOnlyPlay;
        if(Act("Skip the wait before the next round",waiting?null:"Only between rounds")) {
            between.Skip();
            Confirm("Skipping...",()=>GameManager.Minigame,"Next round loading","The wait was not skipped",5f);
        }
        if(Act("Finish practice after this round",practiceFinishing?"Already finishing":null)) {
            practiceFinishing=true;
            Note("Practice will finish after this round; the game then shows results and returns to the lobby",Feedback.Info);
        }
        Reason("To pick a different minigame, select it above. It is used from the next round that gets picked.");
    }
}
