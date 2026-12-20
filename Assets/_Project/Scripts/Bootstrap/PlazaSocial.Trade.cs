using System;
using System.Collections.Generic;
using System.Linq;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using PawArena.Core.Match;
using PawArena.Core.Profiles;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Inventory;
using PawArena.Gameplay.Maps;
using PawArena.UI;
using PawArena.UI.Events;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;

namespace PawArena.Bootstrap
{
    public sealed partial class PlazaSocial
    {
        private readonly HashSet<string> _practiceOffers = new();

        public void OpenInvite() => Invite(_showSocial ? OpenRanked : null);

        private void Invite(Action back, bool friends = false)
        {
            Page("Invite",friends?"Friends":"Invite",696,784,back,false);
            var field = Box(_panel,"Search","Wallet",0,324,634,92);
            var input = field.gameObject.AddComponent<TMP_InputField>();
            var label = Txt(field,"",0,0,563,69,32,null,true);
            var placeholder = Txt(field,"Search players",0,0,563,69,32,Ice,true);
            input.targetGraphic = field.GetComponent<Image>();
            input.targetGraphic.raycastTarget = true;
            input.textViewport = Rect(field,"Viewport",0,0,570,74);
            label.transform.SetParent(input.textViewport,false);
            placeholder.transform.SetParent(input.textViewport,false);
            label.enableAutoSizing = false;
            input.textComponent = label;
            input.placeholder = placeholder;
            input.characterLimit = 28;
            var list = Scroll(_panel,"Players",-5,0,620,521,Players.Length*96);
            var empty = Txt(_panel,"",0,0,570,174,33,Ice);
            var rows = new RectTransform[Players.Length];
            for (int i=0;i<Players.Length;i++)
            {
                int peer=i;
                string id=RankSeason.BotId(i+1);
                bool added=Season.Friends.Contains(id);
                var row=rows[i]=Box(list,"Player"+i,"Navy",0,0,615,90);
                Graphic(row,"Avatar",Avatar(i),-257,0,75,78);
                Txt(row,Players[i],-104,17,218,46,31,null,true);
                Txt(row,"Bot   •   "+RankSeason.Title(Season.Bots[i]),-80,-21,265,36,22,Ice,true);
                Btn(row,"Friend"+i,added?"-":"+",added?"Red":"Blue",66,0,60,60,()=>
                {
                    if (added) Season.Friends.Remove(id);
                    else Season.Friends.Add(id);
                    _profile.Save();
                    Invite(back,friends);
                });
                Btn(row,"Invite"+i,_partner==Players[i]?"Leave":"Invite",_partner==Players[i]?"Red":"Green",204,0,175,65,()=>
                {
                    if (Server.Ranked)
                    {
                        Notice("Party locked","Cancel matchmaking before changing partners.",()=>Invite(back,friends));
                        return;
                    }
                    if (_partner==Players[peer]) { _partner=null; Invite(back,friends); return; }
                    _partner=Players[peer];
                    _hint=_partner+" joined your Duos party   •   Local bot";
                    OpenRanked();
                });
            }
            void Search(string text)
            {
                var query=text.Trim();
                int n=0;
                for (int i=0;i<rows.Length;i++)
                {
                    bool match=(!friends || Season.Friends.Contains(RankSeason.BotId(i+1))) &&
                        Players[i].IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
                    rows[i].gameObject.SetActive(match);
                    if (match) n++;
                }
                list.sizeDelta=new Vector2(620,Math.Max(520,n*96));
                list.anchoredPosition=Vector2.zero;
                int index=0;
                foreach(var row in rows)
                {
                    if (row.gameObject.activeSelf) row.anchoredPosition=Vector2.up*(list.rect.height/2-48-96*index++);
                }
                empty.text=n>0?"":friends && query.Length==0?"Use + in All players to add friends.":"No players found";
            }
            input.onValueChanged.AddListener(Search);
            Search("");
            Btn(_panel,"InviteFriends",friends?"All players":"Invite friends","Gold",0,-324,620,89,()=>Invite(back,!friends));
        }

        private void OpenTrading()
        {
            Page("Trading","Trading",831,609);
            Txt(_panel,"Pick who to trade with",0,248,734,75,46,Ice);
            var list=Scroll(_panel,"Traders",-7,-32,769,490,Players.Length*126);
            for (int i=0;i<Players.Length;i++)
            {
                int peer=i;
                var row=Box(list,"Trader"+i,"Navy",0,list.rect.height/2-62-i*126,759,116);
                Graphic(row,"Avatar",Avatar(i),-308,0,108,107);
                Txt(row,Players[i],-99,16,296,63,42,null,true);
                Txt(row,"Local bot",-100,-31,294,39,25,Ice,true);
                var button=Btn(row,"Trade"+i,"","Green",224,0,258,88,()=>Offer(peer));
                var arrow=_tradeButton.transform.Find("Nav_TradingIcon")?.GetComponent<Image>();
                if (arrow) Graphic(button.transform,"Swap",arrow.sprite,-80,0,73,72);
                Txt(button.transform,"Trade",34,0,175,77,42);
            }
        }

        private List<ItemDescriptor> Stock(int peer, ItemDescriptor give)
        {
            var pool=_items.Items.Where(i=>InventoryService.IsTransferable(i) && i.Rarity==give.Rarity &&
                i.ItemId!=give.ItemId && !_profile.Inventory.IsPermanentlyOwned(i.ItemId) && Icon(i.ItemId))
                .OrderBy(i=>i.ItemId,StringComparer.Ordinal).ToArray();
            var stock=new List<ItemDescriptor>();
            for(int i=0;i<Math.Min(6,pool.Length);i++) stock.Add(pool[(peer*3+i)%pool.Length]);
            return stock;
        }

        private void Offer(int peer,ItemDescriptor give=null,ItemDescriptor get=null,bool practice=false)
        {
            var inv=_profile.Inventory;
            var all=_items.Items.Where(i=>InventoryService.IsTransferable(i) && inv.IsOwned(i.ItemId) &&
                !inv.IsEquipped(i.ItemId) && Icon(i.ItemId)).OrderBy(i=>i.Rarity).ThenBy(i=>i.DisplayName).ToArray();
            var owned=all.Where(i=>inv.IsPermanentlyOwned(i.ItemId)).ToList();
            var preview=all.Where(i=>!inv.IsPermanentlyOwned(i.ItemId) && !_practiceOffers.Contains(i.ItemId)).ToList();
            if (owned.Count==0 && preview.Count>0) practice=true;
            var personal=practice?preview:owned;
            Page("Exchange","Trade with "+Players[peer],1330,734,OpenTrading);
            Txt(_panel,practice?"Practice   •   Preview items only":"One item each   •   Same rarity",0,311,1150,68,39,practice?Gold:Ice);
            void Side(bool mine,List<ItemDescriptor> items,ItemDescriptor selected,float x)
            {
                var holder=Box(_panel,mine?"Yours":"Theirs","Wallet",x,35,606,470);
                Txt(holder,mine?"Your items":Players[peer]+"   •   Bot",0,193,564,59,35);
                if (items.Count==0)
                {
                    var msg=mine?"No eligible items. Unequip a coin or egg cosmetic to trade.":give==null?"Pick your item first.":"No matching items available.";
                    var t=Txt(holder,msg,0,0,508,170,32,Ice);
                    t.textWrappingMode=TextWrappingModes.Normal;
                    return;
                }
                float height=Mathf.CeilToInt(items.Count/3f)*180;
                var list=Scroll(holder,"Items",-6,-28,558,362,height);
                int chosen=items.FindIndex(item=>item.ItemId==selected?.ItemId);
                if (chosen>=6) list.anchoredPosition=Vector2.up*Mathf.Min(height-362,180*(chosen/3-1));
                for(int i=0;i<items.Count;i++)
                {
                    var item=items[i];
                    string skin=PlazaStyle.RaritySkin(item.Rarity);
                    var card=Btn(list,(mine?"Give_":"Get_")+item.ItemId,"",skin,(i%3-1)*184,height/2-89-i/3*180,168,168,
                        ()=>Offer(peer,mine?item:give,mine?null:item,practice)).transform;
                    Graphic(card,"Item",Icon(item.ItemId),0,15,126,120);
                    Txt(card,item.DisplayName,0,-57,157,42,25);
                    if (item.ItemId==selected?.ItemId)
                    {
                        var tag=Box(card,"Selected","Green",0,64,155,41);
                        Txt(tag,"Selected",0,0,145,39,24);
                    }
                }
            }
            Side(true,personal,give,-317);
            Side(false,give==null?new List<ItemDescriptor>():Stock(peer,give),get,317);
            if (preview.Count>0 && owned.Count>0)
                Btn(_panel,"PracticeToggle",practice?"My items":"Practice","Blue",-408,-277,308,87,()=>Offer(peer,null,null,!practice));
            Btn(_panel,"ReviewTrade","Review",get==null?"Gray":"Green",0,-277,352,93,()=>
            {
                if (get!=null) Review(peer,give,get,practice);
            }).interactable=get!=null;
            if (get!=null) Txt(_panel,"Bot ready",408,-277,313,84,36,Mint);
        }

        private void Review(int peer,ItemDescriptor give,ItemDescriptor get,bool practice)
        {
            Page("Review","Confirm trade",951,606,()=>Offer(peer,give,get,practice));
            Txt(_panel,practice?"Practice only   •   Inventory stays unchanged":"This exchange is final",0,235,862,70,39,Gold);
            for(int i=0;i<2;i++)
            {
                var item=i==0?give:get;
                var card=Box(_panel,"Offer","Navy",i==0?-218:218,26,379,337);
                Txt(card,i==0?"You give":"You receive",0,124,356,55,33,Ice);
                Graphic(card,"Item",Icon(item.ItemId),0,0,212,200);
                Txt(card,item.DisplayName,0,-125,346,65,35);
            }
            Btn(_panel,"DeclineTrade","Cancel","Red",-202,-220,322,90,Close);
            bool committed=false;
            Btn(_panel,"ConfirmTrade","Confirm","Green",202,-220,322,90,()=>
            {
                if (committed) return;
                committed=true;
                bool ok=false;
                try
                {
                    if (Stock(peer,give).Any(i=>i.ItemId==get.ItemId))
                    {
                        if (practice) ok=_practiceOffers.Add(give.ItemId);
                        else if (_profile.Inventory is InventoryService inv) ok=inv.Exchange(give.ItemId,get.ItemId,_profile.Save);
                    }
                }
                catch(Exception e) { Debug.LogWarning("Trade could not be saved. "+e.Message); }
                Notice(ok?practice?"Practice complete":"Trade complete":"Trade cancelled",
                    ok?give.DisplayName+"  to  "+get.DisplayName+(practice?"\nNo saved items changed.":"\nCheck your Inventory."):"The offer is no longer available.",OpenTrading);
            });
        }
    }
}
