// Board controls change a player only at moments the game itself would: when the player is idle or
// waiting for input, no board action is running and the game is not paused. Rolling while the map
// was open, or changing an inventory that was open or in use, left turns stuck.
public partial class PartyCameraFix {
    static readonly HarmonyLib.AccessTools.FieldRef<GameBoardController,BoardAction> CurrentAction=
        HarmonyLib.AccessTools.FieldRefAccess<GameBoardController,BoardAction>("currentAction");

    // Why this player cannot be changed right now, or null when it is safe.
    static string BusyReason(BoardPlayer player) {
        if(!player || player.GamePlayer==null) return "Player left the board";
        string name=player.GamePlayer.Name;
        switch(player.PlayerState) {
            case BoardPlayerState.Idle:
            case BoardPlayerState.GetTurnInput:
                return null;
            case BoardPlayerState.ViewingMap: return name+" is viewing the map. Close the map first";
            case BoardPlayerState.InventoryOpen: return name+" has the inventory open";
            case BoardPlayerState.ItemEquipped:
            case BoardPlayerState.ItemUsing: return name+" is using an item";
            case BoardPlayerState.Moving:
            case BoardPlayerState.MoveOffset:
            case BoardPlayerState.MoveArc:
            case BoardPlayerState.MoveTeleport:
            case BoardPlayerState.MoveJump: return name+" is moving";
            case BoardPlayerState.WaitingIntersection:
            case BoardPlayerState.CompletedDirectionChoice: return name+" is choosing a direction";
            case BoardPlayerState.MakingInteractionChoice:
            case BoardPlayerState.Interacting:
            case BoardPlayerState.CompletedInteraction: return name+" is at a board event";
            default: return name+" is busy ("+player.PlayerState+")";
        }
    }

    // Why the board cannot take an action right now, or null.
    static string BoardBusyReason(GameBoardController board) {
        if(GameManager.IsGamePaused) return "Unpause the game first";
        if(CurrentAction(board)!=null) return "Wait for the current board action to finish";
        return null;
    }
}
