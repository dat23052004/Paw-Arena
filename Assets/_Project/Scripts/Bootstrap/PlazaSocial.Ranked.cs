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
        private static readonly string[] Tiers = { "Gold", "Navy", "Gold", "Ice", "Epic", "Mythic" };
        private static readonly Color[] Light =
        {
            new Color32(255,217,157,255), new Color32(207,237,255,255), new Color32(255,241,89,255),
            new Color32(91,255,255,255), new Color32(253,171,255,255), new Color32(255,153,137,255)
        };
        private static readonly string[] Skins = { "fur_ginger","fur_porcelain","fur_gold","fur_crystal","fur_oni_ronin","fur_galaxy_emperor" };
        private static readonly string[] Extras = { "fur_cinder","fur_glitch","fur_black_widow","fur_frankencat","fur_death_moth","fur_cathulhu" };
        private static readonly int[] Prizes = { 250,500,1000,2500,5000,10000 };
        private string _partner;
        private string _hint;

        private RectTransform TierCard(Transform parent,int tier,float x,float y,float w,float h)
        {
            var card = Box(parent,"Tier",Tiers[tier],x,y,w,h);
            if (tier == 0) card.GetComponent<Image>().color = new Color32(222,164,129,255);
            if (tier == 1) card.GetComponent<Image>().color = new Color32(184,212,255,255);
            bool hero = w>600;
            PlazaRadiance.Create(card,hero ? 131 : 0,hero ? 126 : h>500 ? 52 : -21,
                hero ? 365 : w*.98f,hero ? 461 : h>500 ? 493 : 341,Light[tier],tier*.81f);
            return card;
        }

        public void OpenRanked() => RankedTab(0);

        private void RankedTab(int tab)
        {
            Page("Ranked","Ranked",1510,780,null,true,3);
            Btn(_panel,"RankInfo","i","Blue",-415,448,78,78,()=>Notice("Ranked rules",
                "Season 1   •   Local matches\nWin +25     Defeat -10     Draw 0\n100 points per division. Rewards use your best score and can be claimed once.",()=>RankedTab(tab)));
            var strip = Box(_panel,"RankTabs","Navy",266,453,803,105);
            for (int i=0;i<3;i++)
            {
                int page = i;
                string name = new[] { "Play","Rewards","Top" }[i];
                Btn(strip,"Rank"+name,name,(tab==3?2:tab)==i?"Green":"Navy",(i-1)*261,0,254,81,()=>RankedTab(page));
            }
            if (tab==0) PlayPanel();
            else if (tab==1) Rewards();
            else Standings(tab==3);
        }

        private static void Podium(Transform parent,float x,float y,float w,Color color)
        {
            var platform=Graphic(parent,"Podium",Art("Podium"),x,y,w,w*.34f);
            platform.preserveAspect=false;
            platform.color=color;
        }

        private void PlayPanel()
        {
            var card=TierCard(_panel,Season.Tier,-415,0,636,731);
            var badge=_hud.RankButton.transform.Find("Nav_RankedIcon")?.GetComponent<Image>();
            Graphic(card,"Emblem",badge?badge.sprite:Icon(Skins[Season.Tier]),-143,202,217,217);
            Txt(card,Season.Rank,-142,49,330,78,54);
            Txt(card,"Season 1",-142,-18,310,54,35,Ice);
            Podium(card,139,-8,295,Light[Season.Tier]);
            Graphic(card,"My fur",Avatar(-1),139,147,321,345);
            var bar=Box(card,"Progress","Wallet",0,-103,560,62);
            float part=Season.Points%100 / 100f;
            if (part>0) Box(bar,"Points","Green",-273*(1-part),0,546*part,50);
            Txt(bar,$"{Season.Points:N0} / {(Season.Points/100+1)*100:N0} points",0,0,548,55,34);
            int step=1;
            while (step<=RankSeason.MaxMilestone && Season.HasClaimed(step)) step++;
            var reward=Btn(card,"NextReward","","Navy",0,-249,565,159,()=>RankedTab(1)).transform;
            if (step<=RankSeason.MaxMilestone)
            {
                Graphic(reward,"Reward",RewardIcon(step),-203,0,117,117);
                Txt(reward,RewardName(step),59,30,393,62,40);
                Txt(reward,Season.CanClaim(step)?"Claim now":$"{step*100-Season.Peak} points to go",59,-34,386,50,33,Gold);
            }
            else Txt(reward,"All rewards claimed",0,0,525,86,44,Gold);

            var ability=Box(_panel,"Loadout","Wallet",321,291,825,145);
            if (!Allowed(Season.Ability) || !_profile.Inventory.IsOwned(Season.Ability)) Season.Ability="ability_dash";
            _items.TryGetDefinition(Season.Ability,out var skill);
            Graphic(ability,"Skill",Icon(Season.Ability),-331,0,119,119);
            Txt(ability,"Ranked ability",-65,31,390,51,32,Ice,true);
            Txt(ability,skill?skill.DisplayName:"Dash",-65,-28,390,65,45,Gold,true);
            Btn(ability,"RankAbility","Change","Green",270,0,238,90,()=>ChooseAbility(Season.Ability));

            for(int i=0;i<2;i++)
            {
                bool duo=i==1;
                string name=duo?"Duos":"Solos";
                var mode=Box(_panel,name,duo?"Red":"Blue",321,duo?-224:69,825,273);
                PlazaRadiance.Create(mode,213,0,391,270,duo ? Light[0] : Light[3],i*1.32f);
                Txt(mode,name,-196,58,356,88,78,null,true);
                var light=duo ? new Color(1,.51f,.34f) : new Color(.44f,.91f,1);
                Podium(mode,duo?161:247,-90,169,light);
                if (duo) Podium(mode,307,-86,155,light);
                Graphic(mode,"Player",Avatar(-1),duo?161:247,14,199,224);
                if (duo)
                {
                    var guest=Graphic(mode,"Partner",Avatar(Math.Max(0,PartnerIndex)),307,13,164,208);
                    if (_partner==null) guest.color=new Color(0,0,.1f,.72f);
                    Btn(mode,"AddPartner",_partner==null?"+ Partner":Players[PartnerIndex],"Green",-14,-63,189,93,OpenInvite);
                }
                Btn(mode,"Play"+name,"Play","Green",-246,-63,251,98,()=>Join(duo));
            }
            if (!string.IsNullOrEmpty(_hint)) Txt(_panel,_hint,0,-419,1360,65,34,Gold);
        }

        private int PartnerIndex => Array.FindIndex(Players,n=>n==_partner);
        private void Join(bool duo)
        {
            if (Server.Ranked && Server.CanQueue)
            {
                if (Server.CurrentAssignment.Mode == (duo ? MatchMode.Duos : MatchMode.Solos)) { _ui.CloseAll(); return; }
                if (!Server.CancelRanked()) return;
            }
            if (!Server.QueueRanked("local-player",duo?MatchMode.Duos:MatchMode.Solos,duo && PartnerIndex>=0?RankSeason.BotId(PartnerIndex+1):null))
            {
                Notice("Ranked",Server.Members[0].IsAfk?"Turn AFK off to enter Ranked.":"Join during the next lobby countdown.",OpenRanked);
                return;
            }
            _hint=null;
            _queuedAt=Time.unscaledTime;
            _seconds=-1;
            _ui.CloseAll();
        }

        private void CancelQueue()
        {
            if (Server.CancelRanked()) _hint="Queue cancelled";
        }

        internal void BeginRanked(CatPlayerCombat player)
        {
            if (_showSocial) _ui.CloseAll();
            if (!_profile.Inventory.IsOwned(Season.Ability) || !Allowed(Season.Ability)) Season.Ability="ability_dash";
            if (AbilityRoster.TryResolve(Season.Ability,out var ability)) player.SetSelectedAbility(ability);
        }

        internal void ResolveRanked(MatchResult result, MatchAssignment assignment)
        {
            int previous=Season.Points;
            if (!Season.Record(result,assignment)) return;
            _hint=$"Last match   {Season.Points-previous:+0;-0;0} points     •     {Season.Wins} wins in {Season.Played} matches";
        }

        private static bool Allowed(string id) => AbilityRoster.TryResolve(id,out var skill) &&
            skill!=CatCombatAbility.CandyHook && skill!=CatCombatAbility.SharkAttack && skill!=CatCombatAbility.WindShurikens;

        private void ChooseAbility(string selected)
        {
            Page("RankedAbility","Choose your Ranked ability",1500,760,OpenRanked);
            var preview=Box(_panel,"Detail","Navy",-546,0,365,714);
            if (!_items.TryGetDefinition(selected,out var item)) return;
            Graphic(preview,"Skill",item.Icon,0,211,230,230);
            Txt(preview,item.DisplayName,0,58,344,71,49);
            Txt(preview,item.Rarity.ToString(),0,3,310,48,33,Ice);
            if (item is AbilityDefinition def) Txt(preview,$"Cooldown    {def.CooldownSeconds:0.#}s",0,-50,314,50,29,Gold);
            var desc=Txt(preview,item.Description,0,-151,321,132,29);
            desc.textWrappingMode=TextWrappingModes.Normal;
            bool owned=_profile.Inventory.IsOwned(selected);
            string state=!Allowed(selected)?"Restricted":!owned?"Locked":Season.Ability==selected?"Equipped":"Equip";
            Btn(preview,"EquipRanked",state,state=="Equip"?"Green":"Blue",0,-283,313,91,()=>
            {
                if (state=="Equipped") { OpenRanked(); return; }
                if (state!="Equip") return;
                Season.Ability=selected;
                _profile.Save();
                OpenRanked();
            });
            for(int group=0;group<2;group++)
            {
                bool allow=group==0;
                float top=318-448*group;
                Txt(_panel,allow?"Allowed in Ranked":"Locked in Ranked",148,top,977,57,42,allow?Mint:new Color32(255,143,107,255),true);
                int i=0;
                foreach(CatCombatAbility skill in Enum.GetValues(typeof(CatCombatAbility)))
                {
                    var id=AbilityRoster.ItemId(skill);
                    if (Allowed(id)!=allow || !_items.TryGetDefinition(id,out var ability)) continue;
                    var tile=Btn(_panel,"Skill_"+id,"",id==selected?"Green":allow?"Navy":"Red",-245+i%6*174,top-126-i/6*179,162,164,()=>ChooseAbility(id)).transform;
                    var icon=Graphic(tile,"Skill",ability.Icon,0,15,124,119);
                    if (!allow || !_profile.Inventory.IsOwned(id)) icon.color=new Color(1,1,1,.45f);
                    Txt(tile,ability.DisplayName,0,-55,148,42,24);
                    if (Season.Ability==id) Txt(tile,"ON",46,51,66,39,26,Gold);
                    i++;
                }
            }
        }

        private static string RewardId(int step) => step%3==0?Skins[step/3]:step%3==2?Extras[step/3]:null;
        private Sprite RewardIcon(int step) => Icon(RewardId(step))??_coinIcon.sprite;
        private string RewardName(int step) => _items.TryGetDefinition(RewardId(step)??"",out var item)?item.DisplayName:$"{Prizes[step/3]:N0} Coins";

        private void Rewards()
        {
            var list=Scroll(_panel,"SeasonTrack",0,10,1440,720,6*412,true);
            var line=Box(list,"Track","Wallet",0,-303,2430,32);
            float fill=Mathf.Clamp01((float)Season.Peak/1700);
            if (fill>0) Box(line,"Fill","Green",(fill-1)*1210,0,2420*fill,24);
            for(int i=0;i<6;i++)
            {
                float x=(i-2.5f)*412;
                var tier=TierCard(list,i,x,152,386,407);
                Txt(tier,RankSeason.Names[i],0,155,360,72,53);
                Txt(tier,i==0?"Starting rank":$"Rank up at {i*300:N0} points",0,97,354,50,28);
                Graphic(tier,"Fur",Icon(Skins[i]),0,-56,241,260);
                if(i>0)
                {
                    int step=i*3;
                    var button=Btn(tier,"Milestone"+step,"","Navy",0,-172,315,63,()=>RewardDetails(step));
                    Txt(button.transform,Season.HasClaimed(step)?"Claimed":Season.CanClaim(step)?"Claim!":RewardName(step),0,0,284,55,29,Season.CanClaim(step)?Mint:Color.white);
                }
                for(int j=1;j<=2;j++)
                {
                    int step=i*3+j;
                    var button=Btn(list,"Milestone"+step,"",Season.CanClaim(step)?"Green":"Navy",x+(j==1?-94:94),-166,175,205,()=>RewardDetails(step)).transform;
                    Graphic(button,"Icon",RewardIcon(step),0,41,99,102);
                    Txt(button,RewardName(step),0,-28,165,47,28);
                    Txt(button,Season.HasClaimed(step)?"Claimed":Season.CanClaim(step)?"Claim!":$"{step*100:N0} pts",0,-73,160,44,27,Gold);
                }
                Txt(list,$"{i*300:N0}",x-153,-303,110,46,27);
            }
            list.parent.GetComponent<ScrollRect>().horizontalNormalizedPosition=Mathf.Clamp01(Season.Tier/4f);
        }

        private void RewardDetails(int step)
        {
            Page("RewardDetail","Rank reward",756,528,()=>RankedTab(1));
            Graphic(_panel,"Prize",RewardIcon(step),0,116,208,205);
            Txt(_panel,RewardName(step),0,-24,685,65,49,Gold);
            bool duplicate=RewardId(step)!=null && _profile.Inventory.IsPermanentlyOwned(RewardId(step));
            Txt(_panel,duplicate?$"Already owned   •   {Prizes[step/3]:N0} coins instead":$"Best score   {Season.Peak:N0} / {step*100:N0}",0,-92,701,52,32,Ice);
            Btn(_panel,"ClaimRank",Season.CanClaim(step)?"Claim":Season.HasClaimed(step)?"Claimed":"Locked",Season.CanClaim(step)?"Green":"Blue",0,-185,320,86,()=>
            {
                if (!Season.CanClaim(step)) return;
                string id=RewardId(step);
                if (id==null || duplicate)
                {
                    var status=_profile.Wallet.TryApply("rank-1-"+step,CurrencyType.Coins,Prizes[step/3],"Season 1","ranked",out _);
                    if (status!=WalletTransactionResult.Success && status!=WalletTransactionResult.DuplicateTransaction) return;
                }
                else if (_profile.Inventory.TryGrant(id)!=InventoryOperationResult.Success) return;
                Season.Claimed|=1<<step;
                _profile.Save();
                RankedTab(1);
            });
        }

        private void Standings(bool friends)
        {
            var hero=TierCard(_panel,Season.Tier,-501,0,457,729);
            Txt(hero,Season.Rank,0,291,408,97,56);
            Podium(hero,0,-91,297,Light[Season.Tier]);
            Graphic(hero,"Player",Avatar(-1),0,73,331,357);
            Txt(hero,"You",0,-170,389,75,54);
            Txt(hero,$"{Season.Points:N0} points    •    {Season.Wins} wins",0,-255,410,72,37,Gold);
            Btn(_panel,"TopLocal","Local",friends?"Navy":"Green",-133,320,213,66,()=>{RankedTab(2);});
            Btn(_panel,"TopFriends","Friends",friends?"Green":"Navy",90,320,211,66,()=>{TopFriends();});
            Txt(_panel,"Season 1",555,321,295,59,35);
            var rows=new List<(int id,int score)>();
            for(int i=0;i<Players.Length;i++)
                if (!friends || Season.Friends.Contains(RankSeason.BotId(i+1))) rows.Add((i,Season.Bots[i]));
            if (!friends && Season.Played>0) rows.Add((-1,Season.Points));
            rows.Sort((a,b)=>b.score!=a.score?b.score.CompareTo(a.score):a.id.CompareTo(b.id));
            float length=6*60+rows.Count*77;
            var list=Scroll(_panel,"Standings",229,24,942,490,length);
            float y=length/2;
            int pos=0;
            for(int i=5;i>=0;i--)
            {
                var strip=Box(list,"Tier"+i,Tiers[i],0,y-28,932,54);
                Txt(strip,RankSeason.Names[i],-180,0,514,48,31,null,true);
                Txt(strip,$"{i*300:N0} pts",324,0,199,48,30);
                y-=60;
                foreach (var entry in rows)
                {
                    if (Math.Min(5,entry.score/300)!=i) continue;
                    var row=Box(list,"Standing"+entry.id,"Navy",0,y-36,932,71);
                    Txt(row,(++pos).ToString(),-413,0,72,56,33,Gold);
                    Graphic(row,"Fur",Avatar(entry.id),-335,0,63,65);
                    Txt(row,entry.id<0?"You":Players[entry.id]+"  •  Bot",-36,0,499,58,33,null,true);
                    Txt(row,entry.score.ToString("N0"),345,0,207,58,33,Gold);
                    y-=77;
                }
            }
            Btn(_panel,"TopAction",friends?"Invite":"Play","Green",-96,-298,278,105,()=>{if(friends) Invite(TopFriends);else OpenRanked();});
            Txt(_panel,friends?"Add a training partner":"Local season standings",375,-300,630,91,39,null,true);
        }

        private void TopFriends() => RankedTab(3);
    }
}
