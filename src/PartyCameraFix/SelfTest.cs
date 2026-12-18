// Developer self-test. Compiled only by "Build.ps1 -SelfTest" and run only when
// UserData/SchummelPartie/selftest.request exists (its text names the phase: persist1, persist2, board).
// It drives the same methods the clickable menu calls, checks the game state, and writes
// selftest.log plus in-game screenshots to UserData/SchummelPartie/selftest/.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using SchummelPartie.setting;
using UnityEngine;

public partial class PartyCameraFix {
    static readonly string TestDirectory=Path.Combine(StateDirectory,"selftest");
    static readonly string TestRequest=Path.Combine(StateDirectory,"selftest.request");
    bool testStarted, waitOk;
    int shot;

    float nextTestDiagnostic;

    partial void SelfTestUpdate() {
        if(testStarted || state==null || !File.Exists(TestRequest)) return;
        if(Time.unscaledTime>=nextTestDiagnostic) {
            nextTestDiagnostic=Time.unscaledTime+10f;
            LoggerInstance.Msg("[SelfTest] request found; MainMenuLoaded="+GameManager.MainMenuLoaded+", menu UI="+(bool)GameManager.MainMenuUIController);
        }
        if(!GameManager.MainMenuLoaded || !GameManager.MainMenuUIController) return;
        testStarted=true;
        try {
            string phase=File.ReadAllText(TestRequest).Trim();
            Directory.CreateDirectory(TestDirectory);
            Log("===== Self-test phase "+phase+" on game "+Application.version+" at "+DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" =====");
            File.Delete(TestRequest);
            Application.runInBackground=true;
            RunPhase(phase);
        } catch(Exception e) {LoggerInstance.Error("[SelfTest] could not start: "+e);}
    }

    void RunPhase(string phase) {
        IEnumerator routine=phase=="persist1" ? Persist1() : phase=="persist2" ? Persist2AndPractice() : phase=="practice" ? PracticeOnly() : phase=="board" ? Board() : null;
        if(routine==null) {Log("Unknown phase "+phase); return;}
        MelonLoader.MelonCoroutines.Start(routine);
    }

    void Log(string line) {
        LoggerInstance.Msg("[SelfTest] "+line);
        File.AppendAllText(Path.Combine(StateDirectory,"selftest.log"),line+Environment.NewLine);
    }
    void Check(bool ok,string what) {Log((ok?"PASS ":"FAIL ")+what);}

    IEnumerator Shot(string name) {
        yield return new WaitForSecondsRealtime(0.6f);
        string path=Path.GetFullPath(Path.Combine(TestDirectory,(++shot).ToString("00")+"-"+name+".png"));
        ScreenCapture.CaptureScreenshot(path);
        Log("screenshot "+path);
        yield return new WaitForSecondsRealtime(0.6f);
    }

    IEnumerator Wait(Func<bool> condition,float timeout) {
        float end=Time.unscaledTime+timeout;
        waitOk=false;
        while(Time.unscaledTime<end) {
            bool done=false;
            try {done=condition();} catch {}
            if(done) {waitOk=true; yield break;}
            yield return null;
        }
    }

    IEnumerator Panel(int which,string name) {
        panelOpen=true; tab=which; scroll=Vector2.zero;
        yield return Shot(name);
    }

    void WriteNext(string phase) {File.WriteAllText(TestRequest,phase);}

    // ---- Phase 1: first-run migration, setup screen, presets; then quit so phase 2 checks persistence.
    IEnumerator Persist1() {
        yield return new WaitForSecondsRealtime(3f);
        Log("migrated from: "+state.MigratedFrom+", selected preset: "+state.SelectedPreset+", setup open: "+setupOpen);
        Check(state.MigratedFrom=="settings.json" && state.SelectedPreset=="My Settings","existing settings.json migrated into preset 'My Settings'");
        var original=Capture();
        string speed;
        original.TryGetValue("Speed/Enabled",out speed);
        Check(speed=="False","Speed override is off");
        Check(setupOpen,"first-run setup screen shown");
        yield return Shot("setup-screen");
        SkipSetup();
        Check(!setupOpen && IsModifiedFrom(original)==0,"closing setup without saving changed nothing");
        File.WriteAllText(Path.Combine(TestDirectory,"original-values.json"),JsonConvert.SerializeObject(original,Formatting.Indented));
        yield return Panel(5,"settings-tab");

        int presetsBefore=state.CustomPresets.Count;
        CreatePreset("SelfTest A");
        var rapid=SettingManager.Get("Tanks","Rapid Fire");
        bool rapidWanted=!(bool)rapid.GetValue();
        rapid.SetValue(rapidWanted);
        winterRoute=false;
        nextPersistCheck=0;
        yield return new WaitForSecondsRealtime(1.5f);
        var a=FindCustom("SelfTest A");
        Check(a!=null && a.Values["Tanks/Rapid Fire"]==Format(rapidWanted) && a.Values["Companion/Winter Maze Route"]=="False","custom preset saved changes automatically");
        Check(RenamePreset(a,"SelfTest Renamed") && state.SelectedPreset=="SelfTest Renamed","custom preset renamed and still selected");
        SwitchPreset(BoardTesting);
        Check(state.SelectedPreset==BoardTesting && !winterRoute,"switched to built-in Board Testing");
        SwitchPreset("SelfTest Renamed");
        Check((bool)rapid.GetValue()==rapidWanted && !winterRoute,"switching back restored the custom preset's values");
        Check(boardAction==0 && cam==null && pending.Count==0,"switching presets started no tile action, camera or pending game action");
        Check(state.CustomPresets.Count==presetsBefore+1,"preset list has the new preset");
        File.WriteAllText(Path.Combine(TestDirectory,"expected.json"),JsonConvert.SerializeObject(new Dictionary<string,string>{{"rapid",Format(rapidWanted)}},Formatting.Indented));
        yield return Panel(5,"presets-after-create");
        Log("Quitting so the next launch can check persistence");
        WriteNext("persist2");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    int IsModifiedFrom(Dictionary<string,string> values) {
        var now=Capture();
        return values.Count(p=>{string v; return !now.TryGetValue(p.Key,out v) || v!=p.Value;});
    }

    MinigameDefinition FindMinigame(Type controller,string nameHint) {
        var all=AllMinigames();
        return all.Find(d=>AssistsFor(d).Any(x=>x.Controller==controller))
            ?? all.Find(d=>MinigameName(d).IndexOf(nameHint,StringComparison.OrdinalIgnoreCase)>=0);
    }

    // ---- Phase 2: persistence after restart, then practice mode with the three assists.
    IEnumerator Persist2AndPractice() {
        yield return new WaitForSecondsRealtime(3f);
        var expected=JsonConvert.DeserializeObject<Dictionary<string,string>>(File.ReadAllText(Path.Combine(TestDirectory,"expected.json")));
        Check(state.SelectedPreset=="SelfTest Renamed","selected custom preset survived a restart");
        Check(Format(SettingManager.Get("Tanks","Rapid Fire").GetValue())==expected["rapid"] && !winterRoute,"preset values survived a restart");
        Check(!setupOpen && state.SetupDone,"setup stays dismissed after restart");
        SwitchPreset("My Settings");
        Check(!IsModified(),"switching to 'My Settings' applied every value stored in it");
        DeletePreset(FindCustom("SelfTest Renamed"));
        yield return Practice();
    }

    IEnumerator PracticeOnly() {
        yield return new WaitForSecondsRealtime(3f);
        yield return Practice();
    }

    IEnumerator Practice() {
        foreach(var def in AllMinigames())
            Log("minigame "+def.MinigameID+" '"+MinigameName(def)+"' controller="+ControllerKey(def)+" assists="+string.Join("/",AssistsFor(def).Select(x=>x.Name).ToArray()));
        var horseGames=MinigamesUsing(typeof(HorseFighterController));
        Log("Horse Fighter: installed minigames using HorseFighterController = "+horseGames.Count+(horseGames.Count==0?" (God Mode cannot run on this game version)":": "+string.Join(", ",horseGames.ToArray())));
        var maze=FindMinigame(typeof(WinterMazeController),"Morphing Maze");
        var tanks=FindMinigame(typeof(TanksController),"Tunneling Tanks");
        Check(maze!=null && tanks!=null && AssistsFor(maze).Count==1,"mapped Morphing Maze and Tunneling Tanks to their assists exactly");
        if(maze==null || tanks==null) yield break;
        horseProtection=tankAim=winterRoute=true;
        state.PracticeMinigameId=(int)maze.MinigameID; state.PracticeBots=3; state.PracticeDifficulty=1; state.PracticeAutoStart=true;
        yield return Panel(3,"practice-tab-menu");
        panelOpen=false;
        Check(PracticeStartBlocker(maze)==null,"practice can start from the main menu");
        BeginPractice(false);
        yield return Wait(()=>GameManager.Minigame is WinterMazeController && GameManager.Minigame.Playable,150);
        Check(waitOk,"practice started "+MinigameName(maze)+" with bots from the menu");
        if(!waitOk) {yield return Shot("practice-start-failed"); yield break;}
        Log("players: "+string.Join(", ",GameManager.Minigame.players.Select(p=>p.GamePlayer.Name+(p.GamePlayer.IsAI?"(bot)":"")).ToArray()));
        var round=GameManager.Minigame;
        route=null;
        yield return Wait(()=>route!=null && route.Length>1 && routeLength>1f,20);
        Log("Winter Maze route: corners="+(route==null?0:route.Length)+", length="+routeLength.ToString("0.0")+", "+routeDiagnostic);
        Check(waitOk,"Winter Maze route to the nearest reachable key was computed for the local player");
        yield return Shot("winter-maze-route");
        yield return Panel(2,"winter-maze-minigame-tab");
        yield return Panel(3,"practice-tab-in-match");
        panelOpen=false;

        // Replay: end the round the way the Replay button does; the next round must be the same minigame.
        int turn=GameManager.Board.CurTurnNum;
        if(round && round.Playable) round.EndRound(1f,1f,true);
        yield return Wait(()=>GameManager.Minigame is WinterMazeController && GameManager.Minigame!=round && GameManager.Minigame.Playable,150);
        Check(waitOk && GameManager.Board.CurTurnNum>turn,"replay loaded "+MinigameName(maze)+" again as the next round (round "+(GameManager.Board?GameManager.Board.CurTurnNum:0)+")");

        // Tanks aim: fire one shot from the local tank straight up; the patch must turn it toward a visible opponent.
        state.PracticeMinigameId=(int)tanks.MinigameID; practiceMinigame=tanks;
        round=GameManager.Minigame;
        if(round && round.Playable) round.EndRound(1f,1f,true);
        yield return Wait(()=>GameManager.Minigame is TanksController && GameManager.Minigame.Playable,150);
        Check(waitOk,"Tanks loaded next");
        if(waitOk) {
            yield return new WaitForSecondsRealtime(3f);
            var tank=GameManager.Minigame.players.Find(IsLocalHuman) as TanksPlayer;
            int aimedBefore=tankAimed;
            var fire=HarmonyLib.AccessTools.Method(typeof(TanksPlayer),"Fire");
            for(int i=0;i<8 && tankAimed==aimedBefore && tank;i++) {
                try {fire.Invoke(tank,new object[]{tank.MidPoint+Vector3.up,Vector3.up});} catch(Exception e) {Log("Fire threw: "+(e.InnerException??e).Message);}
                yield return new WaitForSecondsRealtime(2.5f);
            }
            Check(tankAimed>aimedBefore,"Tanks aim assist redirected a shot from the local tank toward a visible opponent (synthetic shot via TanksPlayer.Fire, not player input)");
            yield return Shot("tanks");
        }

        // Finish practice.
        practiceFinishing=true;
        round=GameManager.Minigame;
        if(round && round.Playable) round.EndRound(1f,1f,true);
        yield return Wait(()=>!GameManager.Board || BoardState(GameManager.Board)==GameBoardState.EndingGame || BoardState(GameManager.Board)==GameBoardState.PummelAwards || !practiceArmed,120);
        Check(waitOk,"finishing practice ended the series instead of starting another round");
        yield return Shot("practice-finished");
        Log("Quitting; next phase is the board test");
        WriteNext("board");
        yield return new WaitForSecondsRealtime(2f);
        Application.Quit();
    }

    // ---- Phase 3: board match with bots: item grant to a non-current player, keys, dice through ActionHitDice.
    IEnumerator Board() {
        yield return new WaitForSecondsRealtime(3f);
        var ui=GameManager.MainMenuUIController;
        ui.DoButtonEvent(MainMenuButtonEventType.GoSingleplayerWindow);
        yield return Wait(()=>GameManager.LobbyController && ZP.Net.NetSystem.IsServer,20);
        Check(waitOk,"local lobby opened");
        yield return new WaitForSecondsRealtime(1.5f);
        var lobby=GameManager.LobbyController;
        int humans,bots;
        CountSlots(lobby,out humans,out bots);
        if(humans==0) {GameManager.RequestLobbySlot(0,null,0); yield return new WaitForSecondsRealtime(1f);}
        lobby.SetLobbyOption(LobbyOption.GameMode,(ulong)PartyGameMode.BoardGame);
        for(int i=0;i<3;i++) {lobby.AddAI(); yield return new WaitForSecondsRealtime(0.5f);}
        CountSlots(lobby,out humans,out bots);
        Log("lobby: humans="+humans+", bots="+bots+", mode="+GameManager.partyGameMode);
        lobby.BeginCountdown();
        yield return Wait(()=>GameManager.Board && GameManager.Board.IsInitialized,180);
        Check(waitOk,"board match with bots loaded");
        if(!waitOk) yield break;
        var board=GameManager.Board;
        BoardPlayer human=null;
        bool diceTested=false, itemToHuman=false, itemToBot=false;
        float end=Time.unscaledTime+420;
        while(Time.unscaledTime<end && board && !(diceTested && itemToHuman && itemToBot)) {
            if(!human) human=board.BoardPlayers.Find(p=>p && p.IsOwner && p.GamePlayer!=null && !p.GamePlayer.IsAI);
            var current=board.CurPlayer;
            var bstate=BoardState(board);
            // The local player rolls: queue a chosen result exactly as the dice buttons do.
            if(human && human.IsRollingDice && DiceBlocker(DicePlayer(board))==null) {
                bool regularTurn=bstate==GameBoardState.PlayTurns && current==human;
                int sequence=diceSequence;
                var startNode=human.CurrentNode;
                if(regularTurn) {panelOpen=true; tab=0; yield return Shot("board-dice-ready"); panelOpen=false;}
                int wanted=regularTurn?4:7;
                QueueDice(board,human,wanted);
                yield return Wait(()=>diceSequence!=sequence && lastDicePlayer==human,8);
                bool applied=waitOk && lastDiceValue==wanted;
                string expectedStatus=human.GamePlayer.Name+" rolled "+wanted;
                yield return Wait(()=>status==expectedStatus,3);
                bool confirmed=waitOk;
                if(!regularTurn) {Check(applied && confirmed,"turn-order dice result 7 applied through ActionHitDice; menu said '"+status+"'"); yield return new WaitForSecondsRealtime(1f); continue;}
                Check(applied && confirmed,"dice result 4 applied through ActionHitDice; menu said '"+status+"'");
                // Finish the turn: at intersections queue ActionChooseDirection like the input handler does.
                int choices=0;
                float turnEnd=Time.unscaledTime+120;
                while(Time.unscaledTime<turnEnd && board.CurPlayer==human) {
                    if(human.PlayerState==BoardPlayerState.WaitingIntersection) {
                        board.QueueAction(new ActionChooseDirection(human.GamePlayer.GlobalID,0));
                        choices++;
                        yield return new WaitForSecondsRealtime(2f);
                        continue;
                    }
                    if(human.PlayerState==BoardPlayerState.MakingInteractionChoice) {Log("turn reached an interaction choice that needs input; stopping here"); break;}
                    yield return null;
                }
                Log("after dice: moved from node "+(startNode?startNode.NodeID:-1)+" to "+(human.CurrentNode?human.CurrentNode.NodeID:-1)+", directions chosen="+choices+", current turn="+(board.CurPlayer?board.CurPlayer.GamePlayer.Name:"none")+", local state="+human.PlayerState);
                Check(human.CurrentNode!=startNode,"the local player moved after the queued dice result (no stuck jump)");
                Check(board.CurPlayer!=human,"the local player's turn ended and passed to the next player");
                diceTested=true;
            }
            if(bstate==GameBoardState.PlayTurns && current && human) {
                var nuke=ActiveItems().FirstOrDefault(i=>i.enumReference.ToString()=="NukeBarrel") ?? ActiveItems().First();
                BoardPlayer target=null;
                if(!itemToHuman && current!=human) target=human;
                else if(!itemToBot) target=board.BoardPlayers.Find(p=>p && p!=current && p.GamePlayer.IsAI);
                if(target) {
                    recipient=target; quietItems=true;
                    int before=target.GetItemCount(nuke.itemIndex), keys=target.Gold;
                    panelOpen=true; tab=1;
                    GiveItem(nuke);
                    yield return Wait(()=>target.GetItemCount(nuke.itemIndex)>before,4);
                    string expectedText=ItemName(nuke)+" given to "+target.GamePlayer.Name;
                    yield return Wait(()=>status==expectedText,2);
                    Check(target.GetItemCount(nuke.itemIndex)>before && status==expectedText,"gave "+ItemName(nuke)+" to "+target.GamePlayer.Name+" while it was "+current.GamePlayer.Name+"'s turn; menu said '"+status+"'");
                    GiveKeys(1);
                    yield return Wait(()=>target.Gold>keys,8);
                    Check(waitOk,"gave 1 key to "+target.GamePlayer.Name+" (not the current player)");
                    yield return Shot("items-tab-"+(target==human?"human":"bot"));
                    panelOpen=false;
                    if(target==human) itemToHuman=true; else itemToBot=true;
                }
            }
            yield return null;
        }
        Check(diceTested,"local player's dice turn was reached and tested");
        Check(itemToHuman && itemToBot,"items given to both a human and a bot who were not taking their turn");
        var balances=board.BoardPlayers.Where(p=>p).ToDictionary(p=>p,p=>p.Gold);
        KeysForEveryone(board,1);
        yield return Wait(()=>balances.All(p=>p.Key.Gold==p.Value+1),8);
        Check(waitOk,"+1 key each changed every player balance");
        KeysForEveryone(board,-1);
        yield return Wait(()=>balances.All(p=>p.Key.Gold==p.Value),8);
        Check(waitOk,"-1 key each restored every player balance");
        if(human && ActiveItems().Any()) {
            recipient=human;
            quietItems=false;
            var testItem=ActiveItems().First();
            int count=human.GetItemCount(testItem.itemIndex);
            GiveItem(testItem);
            yield return Wait(()=>human.GetItemCount(testItem.itemIndex)>count,4);
            Check(waitOk,"grant with pickup effects enabled changed inventory");
        }
        var destination=board.BoardNodes.FirstOrDefault(n=>n && board.CurPlayer && n!=board.CurPlayer.CurrentNode);
        if(destination && GameManager.KeyController) {
            int before=GameManager.KeyController.CurKeyID;
            ToggleBoardAction(2,"Testing key spawn");
            ApplyBoardTile(board,destination);
            yield return Wait(()=>GameManager.KeyController.CurKeyID!=before,4);
            Check(waitOk,"tile action spawned a key");
            ToggleBoardAction(1,"Testing teleport");
            var selected=tileRecipient;
            ApplyBoardTile(board,destination);
            yield return Wait(()=>selected && selected.CurrentNode==destination,5);
            Check(waitOk,"tile action moved the selected player");
        }
        Log("Board self-test finished");
        yield return new WaitForSecondsRealtime(2f);
        Application.Quit();
    }
}
