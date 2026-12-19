using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Item picker: names, icons and the item list come from the installed game at runtime.
public partial class PartyCameraFix {
    static readonly string[] ItemCategories={"All","Favorites","Attack","Trap","Movement","Support","Other"};
    int itemCategory;

    // The game has no item categories, so the picker groups known items by what they do. New or modded items go to Other.
    static string CategoryOf(ItemDetails item) {
        switch(item.enumReference.ToString()) {
            case "BoxingGlove": case "Shotgun": case "WreckingBall": case "RocketSkewer":
            case "GigaLaser": case "NukeBarrel": case "SummoningStaff": return "Attack";
            case "BeeHive": case "TacticalCactus": case "Present": return "Trap";
            case "Magnet": case "SwapItem": return "Movement";
            case "HealthKit": return "Support";
            default: return "Other";
        }
    }

    static string ItemName(ItemDetails item) {
        string name=null;
        try {name=item.TranslatedName;} catch {}
        if(string.IsNullOrEmpty(name) || name.StartsWith("ITEM_") || name.Contains("/"))
            name=System.Text.RegularExpressions.Regex.Replace(item.enumReference.ToString(),"([a-z])([A-Z])","$1 $2");
        return name;
    }

    static string ItemKey(ItemDetails item) {return item.isWorkshop ? "workshop:"+item.itemID : item.enumReference.ToString();}

    static bool DrawIcon(ItemDetails item,Rect rect) {
        Sprite sprite=null;
        try {sprite=item.Icon;} catch {}
        if(sprite!=null && sprite.texture!=null) {
            var texture=sprite.texture;
            var area=sprite.textureRect;
            GUI.DrawTextureWithTexCoords(rect,texture,new Rect(area.x/texture.width,area.y/texture.height,area.width/texture.width,area.height/texture.height));
            return true;
        }
        if(item.iconTexture!=null) {GUI.DrawTexture(rect,item.iconTexture,ScaleMode.ScaleToFit); return true;}
        return false;
    }

    IEnumerable<ItemDetails> ActiveItems() {
        var list=GameManager.ItemList;
        if(list==null || list.items==null) yield break;
        foreach(var item in list.items)
            if(item!=null && list.IsItemActive(item.itemIndex)) yield return item;
    }

    string ItemBlocker(GameBoardController board) {
        if(!board || !board.IsInitialized) return "Start a board match first";
        if(!ZP.Net.NetSystem.IsServer) return "Host only";
        if(!recipient) return "Select a recipient";
        // Changing an inventory that is open or in use (or mid-move) can leave that player's turn stuck.
        string busy=BusyReason(recipient);
        if(busy!=null) return "Wait: "+busy;
        return null;
    }

    void GiveItem(ItemDetails item) {
        var target=recipient;
        byte index=item.itemIndex;
        int before=target.GetItemCount(index);
        if(before>=255) {Note(target.GamePlayer.Name+" cannot hold more "+ItemName(item),Feedback.Error); return;}
        string label=ItemName(item);
        if(!target.GiveItem(index,!quietItems,Vector3.zero)) {
            Note("The game rejected "+label+" for "+target.GamePlayer.Name,Feedback.Error);
            return;
        }
        Confirm("Giving "+label+" to "+target.GamePlayer.Name+"...",
            ()=>target && target.GetItemCount(index)>before,
            label+" given to "+target.GamePlayer.Name,
            "The game did not add "+label+" to "+target.GamePlayer.Name+"'s inventory",3f);
    }

    void GiveKeys(int amount) {
        var target=recipient;
        int before=target.Gold;
        if(amount>0) target.GiveGold(amount,true);
        else if(before<=0) {Note(target.GamePlayer.Name+" has no keys to remove",Feedback.Error); return;}
        else target.RemoveGold(-amount,false,false);
        string what=Math.Abs(amount)+" key"+(Math.Abs(amount)==1?"":"s");
        Confirm((amount>0?"Giving ":"Removing ")+what+"...",
            ()=>target && (amount>0 ? target.Gold>=before+amount : target.Gold<before),
            (amount>0 ? what+" given to " : what+" removed from ")+target.GamePlayer.Name+" (now "+target.Gold+")",
            "Key count for "+target.GamePlayer.Name+" did not change",8f);
    }

    void DrawRecipients(GameBoardController board) {
        GUILayout.Label("Recipient",panelHint);
        foreach(var candidate in board.BoardPlayers) {
            if(!candidate || candidate.GamePlayer==null) continue;
            string label=candidate.GamePlayer.Name+"  ("+candidate.Gold+" keys"+(candidate.GamePlayer.IsAI?", bot":"")+(candidate==board.CurPlayer?", current turn":"")+")";
            if(GUILayout.Toggle(recipient==candidate,label,"Button")) recipient=candidate;
        }
        if(recipient && !board.BoardPlayers.Contains(recipient)) recipient=null;
    }

    void DrawInventory(BoardPlayer player) {
        GUILayout.Label("Inventory of "+player.GamePlayer.Name+": "+player.Gold+" keys",panelHint);
        GUILayout.BeginHorizontal();
        int shown=0;
        foreach(var item in ActiveItems()) {
            int count=player.GetItemCount(item.itemIndex);
            if(count<=0) continue;
            var rect=GUILayoutUtility.GetRect(44,44,GUILayout.Width(44),GUILayout.Height(44));
            GUI.Box(rect,GUIContent.none);
            if(!DrawIcon(item,new Rect(rect.x+4,rect.y+4,36,36))) GUI.Label(rect,ItemName(item).PadRight(2).Substring(0,2));
            GUI.Label(new Rect(rect.x+24,rect.y+26,22,18),"x"+count);
            if(++shown%8==0) {GUILayout.EndHorizontal(); GUILayout.BeginHorizontal();}
        }
        if(shown==0) GUILayout.Label("No items",reasonStyle);
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
    }

    void DrawItems() {
        var board=GameManager.Board;
        if(!board || !board.IsInitialized) {recipient=null; Reason("Start a board match to give items and keys."); return;}
        DrawRecipients(board);
        string blocked=ItemBlocker(board);
        if(recipient) DrawInventory(recipient);
        GUILayout.Space(4);
        bool old=GUI.enabled;
        GUI.enabled=old && blocked==null;
        GUILayout.BeginHorizontal();
        if(GUILayout.Button("+1 key") && blocked==null) GiveKeys(1);
        if(GUILayout.Button("+5 keys") && blocked==null) GiveKeys(5);
        GUI.enabled=old && blocked==null && recipient.Gold>0;
        if(GUILayout.Button("-1 key") && blocked==null && recipient.Gold>0) GiveKeys(-1);
        GUI.enabled=old;
        GUILayout.EndHorizontal();
        if(blocked!=null) Reason("Keys: "+blocked);
        else if(recipient.Gold<=0) Reason("-1 key: "+recipient.GamePlayer.Name+" has no keys");
        quietItems=GUILayout.Toggle(quietItems,"Hide item pickup popup",panelToggle);
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Search",GUILayout.Width(52));
        itemSearch=GUILayout.TextField(itemSearch??"");
        if(GUILayout.Button("Clear",GUILayout.Width(52))) itemSearch="";
        GUILayout.EndHorizontal();
        itemCategory=GUILayout.SelectionGrid(itemCategory,ItemCategories,4);
        string category=ItemCategories[itemCategory];
        int listed=0;
        foreach(var item in ActiveItems().OrderBy(ItemName)) {
            string name=ItemName(item), key=ItemKey(item);
            bool favorite=state!=null && state.FavoriteItems.Contains(key);
            if(category=="Favorites" && !favorite) continue;
            if(category!="All" && category!="Favorites" && CategoryOf(item)!=category) continue;
            if(itemSearch.Length>0 && name.IndexOf(itemSearch,StringComparison.OrdinalIgnoreCase)<0 && item.enumReference.ToString().IndexOf(itemSearch,StringComparison.OrdinalIgnoreCase)<0) continue;
            listed++;
            GUILayout.BeginHorizontal();
            if(GUILayout.Button(favorite?"\u2605":"\u2606",GUILayout.Width(30),GUILayout.Height(40)) && state!=null) {
                if(favorite) state.FavoriteItems.Remove(key); else state.FavoriteItems.Add(key);
                SaveState();
            }
            var iconRect=GUILayoutUtility.GetRect(40,40,GUILayout.Width(40),GUILayout.Height(40));
            DrawIcon(item,iconRect);
            GUI.enabled=old && blocked==null;
            string owned=recipient ? "  (has "+recipient.GetItemCount(item.itemIndex)+")" : "";
            if(GUILayout.Button(name+"   \u00b7 "+CategoryOf(item)+owned,GUILayout.Height(40)) && blocked==null) GiveItem(item);
            GUI.enabled=old;
            GUILayout.EndHorizontal();
        }
        if(blocked!=null) Reason("Giving items: "+blocked);
        if(listed==0) Reason(category=="Favorites" ? "No favorites yet. Click the star next to an item." : "No items match the search.");
    }
}
