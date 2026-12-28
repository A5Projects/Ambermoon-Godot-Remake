using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using static Interface;

public partial class Expedition
{
    int _speaker;
    Dialogue.Reply? _pendingReply;
    readonly HashSet<int> _mentioned = new();
    string _itemVerb = "";
    int _itemRow,_offerMember=1,_transferAmount=10;
    string _transferStatus="";

    private Dialogue.Reply ResolveReply(string verb,int word=0,int bagIndex=-1,int owner=1)=>
        _dialogue.Resolve(Journal,_speaker,verb,word,bagIndex,owner,SelectedMemberId);

    internal void TalkTo(int speaker)
    {
        if (!_dialogue.SharesLanguage(Journal,speaker))
        {
            ShowPage("language",_dialogue.Name(speaker),"You do not speak the same language.",
                _dialogue.Portrait(speaker,PortraitsRedrawn),"Return",ClosePage);
            return;
        }
        _speaker = speaker;
        _itemVerb = "";
        _transferStatus = "";
        _mentioned.Clear();
        var greeting = ResolveReply("Talk");
        PresentReply("greeting",greeting,speaker == 1 ? GameText.F($"Say “{_dialogue.Word(0)}”") : "Farewell",
            speaker == 1 ? () => SayKeyword(0) : Farewell);
    }

    private void PresentReply(string page,Dialogue.Reply reply,string action,Action next)
    {
        _pendingReply = reply;
        _itemVerb = "";
        _mentioned.UnionWith(reply.Keywords);
        if(reply.TakeItems)
        {
            int replyMember=SelectedMemberId;
            action="Take items";
            next=()=> {
                if (SelectedMemberId!=replyMember)
                {
                    var fresh=ResolveReply("Talk");
                    if (!fresh.TakeItems) { PresentReply(page,fresh,"Farewell",Farewell); return; }
                    _pendingReply=fresh;
                }
                AcknowledgeReply(takeItems:true);
                ShowPage(page,_dialogue.Name(_speaker),reply.Text,_dialogue.Portrait(_speaker,PortraitsRedrawn),"Farewell",Farewell);
            };
        }
        else if (reply.LeavesParty)
        {
            action="Dismiss";
            next=()=> { AcknowledgeReply(confirmDismiss:true); ClosePage(); };
        }
        else if (reply.EndsConversation)
        {
            action="Leave";
            next=ClosePage;
        }
        ShowPage(page,_dialogue.Name(_speaker),reply.Text,_speaker == 1 ? GrandfatherPortrait : _dialogue.Portrait(_speaker,PortraitsRedrawn),action,next);
    }

    private void AcknowledgeReply(bool takeItems=false,bool confirmDismiss=false)
    {
        bool wasMember=_speaker<0 && Journal.Party.Contains(-_speaker);
        var reply=_pendingReply;
        _pendingReply=null;
        if(reply!=null && (!reply.TakeItems || takeItems) && (!reply.LeavesParty || confirmDismiss)) reply.Acknowledge();
        if (_speaker<0) UpdateCompanionLocation(-_speaker,wasMember);
    }

    private void CancelDismiss()
    {
        _pendingReply=null;
        _itemVerb="";
        if (_speaker<0 && Journal.Party.Contains(-_speaker))
            PresentReply("greeting",ResolveReply("Talk"),"Farewell",Farewell);
        else
            ClosePage();
    }

    private void SayKeyword(int id)
    {
        AcknowledgeReply();
        var reply = ResolveReply("Keyword",id);
        string page = _speaker == 1 && id == 0 ? Journal.Introduced ? "repeat" : "story" : "keyword";
        PresentReply(page,reply,page == "story" ? GameText.F($"Remember “{_dialogue.Word(1)}”") : "Farewell",Farewell);
    }

    private void Farewell()
    {
        AcknowledgeReply();
        var reply = ResolveReply("Leave");
        if (reply.Text.Length == 0) { ClosePage(); return; }
        PresentReply("farewell",reply,"Leave",() => { AcknowledgeReply(); ClosePage(); });
    }

    private void OfferItem(int index)
    {
        string verb=_itemVerb;
        var slot=Journal.Vitals.ReadSlots(_offerMember)[index];
        if (slot.Empty || slot.Immovable) return;
        AcknowledgeReply();
        var reply=ResolveReply(verb,slot.Id,index,_offerMember);
        PresentReply("item-reply",reply,"Farewell",Farewell);
    }

    private void BeginOverlay(string page)
    {
        _followingPointer=false;
        _freeMouseHold=false;
        RemoveOverlay();
        Page = page;
        House.InputEnabled = false;
        UpdatePointer();
        ApplyFrameRateCap();
        _veil = new ColorRect { Color = new Color(.035f,.032f,.025f,.64f) };
        AddChild(_veil);
        _veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _veil.AddChild(_overlay);
        _overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        _overlay.OffsetLeft = -480; _overlay.OffsetRight = 480;
        _overlay.OffsetTop = -300; _overlay.OffsetBottom = 300;
        _menuButton.Visible=false;
        UpdateQuickMenuVisibility();
        AddMenuNavigation(page);
    }

    internal (Control Stage, int W, int H, StoneHoverHost Hover) BeginStoneOverlay(
        string page, string title, string? subtitle = null,
        Action<int>? onRailPick = null, Func<int, string?>? railDimReason = null,
        int? activeRailId = null, bool showFundsInTopBar = false, Action? onResize = null,
        Action<int, string>? onRailDropItem = null)
    {
        _followingPointer = false;
        _freeMouseHold = false;
        RemoveOverlay(refreshParty: false);
        Page = page;
        House.InputEnabled = false;
        UpdatePointer();

        _stoneFullScreen = true;
        UpdateWorldViewportRendering();
        ApplyFrameRateCap();
        _railPick = onRailPick;
        _railDropItem = onRailDropItem;
        _railDimReason = railDimReason;
        _railActiveOverride = activeRailId;

        var root = new Control { Name = "StoneVeil", MouseFilter = MouseFilterEnum.Stop };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _veil = root;

        StoneUi.GapCanvas(root);
        string sub = subtitle ?? Items.Title(WorldAtlas.Find(MapId)?.Name ?? "");
        StoneUi.TopBar(root, title, sub, Journal.Party.TimeSlot,
            showFundsInTopBar ? Journal.Inventory.Gold : null,
            showFundsInTopBar ? Journal.Inventory.Food : null);

        int topOffset = AddStoneMenuNavigation(root, page) ? 62 : 26;

        var stage = new Control { Name = "StoneStage", MouseFilter = MouseFilterEnum.Ignore };
        root.AddChild(stage);
        stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        stage.OffsetLeft = PartyOverlayMargin;
        stage.OffsetTop = topOffset;
        stage.OffsetRight = 0;
        stage.OffsetBottom = 0;
        _overlay = stage;

        var hover = StoneUi.CreateHoverHost(stage);

        // Keep flush-left party portrait rail active & clickable above the full-screen dialog backdrop.
        if (_partyBackdrop != null) MoveChild(_partyBackdrop, GetChildCount() - 1);
        if (_partyRail != null) MoveChild(_partyRail, GetChildCount() - 1);
        RefreshParty();

        _menuButton.Visible = false;
        UpdateQuickMenuVisibility();

        var view = GetViewportRect().Size;
        int w = Math.Max(886, Mathf.RoundToInt(view.X) - PartyOverlayMargin);
        int h = Math.Max(538, Mathf.RoundToInt(view.Y) - topOffset);

        if (onResize != null)
        {
            var lastSize = new Vector2I(w, h);
            root.Resized += () =>
            {
                if (_veil != root) return;
                var cur = GetViewportRect().Size;
                var next = new Vector2I(Math.Max(886, Mathf.RoundToInt(cur.X) - PartyOverlayMargin),
                    Math.Max(538, Mathf.RoundToInt(cur.Y) - topOffset));
                if (next != lastSize)
                {
                    lastSize = next;
                    RefreshParty();
                    onResize();
                }
            };
        }

        return (stage, w, h, hover);
    }

    void ShowStoryPage(string page,string title,string words,int? imageIndex,Action next)
    {
        if(imageIndex==null) { ShowPage(page,title,words,null,"Continue",next); return; }
        var (stage,w,h,_)=BeginStoneOverlay(page,title,Items.Title(WorldAtlas.Find(MapId)?.Name??""),
            activeRailId:SelectedMemberId,onResize:()=>ShowStoryPage(page,title,words,imageIndex,next));
        _primary=next;
        const int pad=10, gap=8;
        int imgH=Math.Clamp((int)((w-pad*2)*276f/960f),220,290);
        var artPanel=StoneUi.Panel(stage,pad,pad,w-pad*2,imgH+16,inset:false,brass:true);
        var artWell=StoneUi.Well(artPanel,8,8,w-pad*2-16,imgH);
        var image=Picture(artWell,$"res://art/interface/events/event_{imageIndex:000}.png",3,3,w-pad*2-22,imgH-6);
        image.Name="EventIllustration";
        image.StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered;

        int botY=pad+imgH+16+gap;
        int botH=h-botY-pad;
        var textPanel=StoneUi.Panel(stage,pad,botY,w-pad*2,botH,inset:false,brass:true);
        int textW=w-pad*2;
        var sheet=StoneUi.Well(textPanel,16,14,textW-32,botH-78);
        _scroll=Put(sheet,new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled },12,10,textW-56,botH-98);
        StoneUi.StyleScrollBar(_scroll);
        var body=new Label { Text=GameText.T(words), AutowrapMode=TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal=SizeFlags.ExpandFill, MouseFilter=MouseFilterEnum.Pass };
        body.AddThemeFontSizeOverride("font_size",14);
        body.AddThemeColorOverride("font_color",StoneUi.Ivory);
        body.AddThemeConstantOverride("line_spacing",3);
        _scroll.AddChild(body);
        StoneUi.BarButton(textPanel,"Continue   ↵",textW-216,botH-52,200,38,next,accent:true);
    }

    private void ShowPage(string page,string title,string words,string? portrait,string action,Action primary,
        string? secondaryLabel=null,Action? secondary=null)
    {
        if (page is "greeting" or "story" or "repeat" or "keyword" or "item-reply" or "party-reply" or "farewell")
        {
            ConversationPanel(page,title,words,portrait,action,primary);
            return;
        }
        if (CombatActive && page=="combat-defeat")
        {
            BeginOverlay(page);
            _primary=primary;
            var cPanel=StoneUi.Panel(_overlay!,86,70,788,460,inset:false,brass:true);
            StoneUi.Heading(cPanel,title,24,18,740,28,14,StoneUi.Amber);
            StoneUi.Rule(cPanel,24,52,740);
            var cWell=StoneUi.Well(cPanel,24,64,740,316);
            _scroll=Put(cWell,new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled },14,12,712,292);
            StoneUi.StyleScrollBar(_scroll);
            var cBody=new Label { Text=GameText.T(words), AutowrapMode=TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal=SizeFlags.ExpandFill };
            cBody.AddThemeFontSizeOverride("font_size",14);
            cBody.AddThemeColorOverride("font_color",StoneUi.Ivory);
            cBody.AddThemeConstantOverride("line_spacing",3);
            _scroll.AddChild(cBody);
            if (secondaryLabel!=null && secondary!=null) StoneUi.BarButton(cPanel,secondaryLabel,312,398,214,40,secondary);
            StoneUi.BarButton(cPanel,action+"   ↵",542,398,222,40,primary,accent:true);
            return;
        }

        var (stage,w,h,_)=BeginStoneOverlay(page,title,Items.Title(WorldAtlas.Find(MapId)?.Name??""),
            activeRailId:SelectedMemberId,onResize:()=>ShowPage(page,title,words,portrait,action,primary,secondaryLabel,secondary));
        _primary=primary;

        const int pad=14;
        int pw=Math.Min(w-pad*2,860);
        int ph=Math.Min(h-pad*2,510);
        int px=(w-pw)/2, py=(h-ph)/2;
        var panel=StoneUi.Panel(stage,px,py,pw,ph,inset:false,brass:true);
        int headTop=16;
        if (portrait!=null)
        {
            var pWell=StoneUi.Well(panel,20,14,54,58);
            Picture(pWell,portrait,4,4,46,50);
            StoneUi.Heading(panel,title,86,28,pw-106,28,14,StoneUi.Amber);
            headTop=82;
        }
        else
        {
            StoneUi.Heading(panel,title,22,18,pw-44,28,14,StoneUi.Amber);
            headTop=54;
        }
        StoneUi.Rule(panel,20,headTop,pw-40);

        int footH=page=="journal" && !_inPartyMenu ? 104 : 68;
        int wellH=ph-headTop-footH-20;
        var sheet=StoneUi.Well(panel,20,headTop+12,pw-40,wellH);
        _scroll=Put(sheet,new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled },14,12,pw-68,wellH-24);
        StoneUi.StyleScrollBar(_scroll);
        var body=new Label { Text=GameText.T(words), AutowrapMode=TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal=SizeFlags.ExpandFill, MouseFilter=MouseFilterEnum.Pass };
        body.AddThemeFontSizeOverride("font_size",14);
        body.AddThemeColorOverride("font_color",StoneUi.Ivory);
        body.AddThemeConstantOverride("line_spacing",3);
        _scroll.AddChild(body);

        if (page=="journal" && !_inPartyMenu)
        {
            int qy=ph-92;
            StoneUi.BarButton(panel,"Inventory",20,qy,108,32,OpenInventory,fontSize:12);
            StoneUi.BarButton(panel,"Atlas",134,qy,82,32,OpenAtlas,fontSize:12);
            StoneUi.BarButton(panel,"Settings",222,qy,124,32,OpenOptions,fontSize:12);
            StoneUi.BarButton(panel,"Console",352,qy,98,32,OpenConsole,fontSize:12);
            StoneUi.BarButton(panel,"Party",456,qy,94,32,OpenParty,fontSize:12);
            StoneUi.BarButton(panel,"Camp",556,qy,94,32,()=>OpenCamp(),fontSize:12);
        }

        int btnY=ph-54;
        if (secondaryLabel!=null && secondary!=null)
            StoneUi.BarButton(panel,secondaryLabel,pw-434,btnY,196,40,secondary);
        StoneUi.BarButton(panel,action+"   ↵",pw-226,btnY,206,40,primary,accent:true);
    }

    private void ConversationPanel(string page,string title,string words,string? portrait,string action,Action next)
    {
        bool confirmDismiss=page=="party-reply" && _pendingReply?.LeavesParty==true;
        bool leaving=page=="farewell" || _pendingReply?.EndsConversation==true;
        bool choosing=_itemVerb.Length!=0;
        bool transferring=_itemVerb is "TransferGold" or "TransferFood";

        void Redraw(string verb,int row=0)
        {
            int position=(int)(_scroll?.ScrollVertical??0);
            if (verb.Length!=0 && _itemVerb.Length==0)
            {
                AcknowledgeReply();
                if (verb is not ("TransferGold" or "TransferFood"))
                {
                    _offerMember=Journal.Vitals.ReadSlots(SelectedMemberId).Any(s=>!s.Empty && !s.Immovable) ? SelectedMemberId :
                        Journal.Party.Members.FirstOrDefault(id=>Journal.Vitals.ReadSlots(id).Any(s=>!s.Empty && !s.Immovable),1);
                    if (_offerMember!=SelectedMemberId) SelectMember(_offerMember,refresh:false);
                }
            }
            _itemVerb=verb;
            _itemRow=row;
            ShowPage(page,title,words,portrait,action,next);
            if (_scroll is { } scroller) scroller.SetDeferred(ScrollContainer.PropertyName.ScrollVertical,position);
        }

        if (transferring)
        {
            int compId=-_speaker;
            if (_offerMember==compId || !Journal.Party.Contains(_offerMember))
                _offerMember=Journal.Party.Members.FirstOrDefault(id=>id!=compId,1);
        }
        else if (choosing && !Journal.Party.Contains(_offerMember))
            _offerMember=SelectedMemberId;

        int activeRail=choosing ? _offerMember : SelectedMemberId;
        var (stage,w,h,hover)=BeginStoneOverlay(
            page,
            "Conversation",
            title,
            onRailPick:id=>
            {
                if (transferring)
                {
                    if (id==-_speaker) return;
                    _offerMember=id;
                    _transferStatus="";
                    Redraw(_itemVerb);
                    return;
                }
                if (choosing)
                {
                    // Switch companion backpack live WITHOUT canceling Give/Show!
                    SelectMember(id,refresh:false);
                    _offerMember=id;
                    _itemRow=0;
                    Redraw(_itemVerb,0);
                    return;
                }
                if (confirmDismiss) return;
                SelectMember(id);
                Redraw("");
            },
            railDimReason:transferring ? (id=>id==-_speaker ? GameText.T("Target") : null) : null,
            activeRailId:activeRail,
            showFundsInTopBar:true,
            onResize:()=>ShowPage(page,title,words,portrait,action,next));

        _primary=next;

        const int pad=10, gap=8;
        const int speakerW=254, rightW=286;
        int topH=Math.Clamp((int)(h*0.44f),240,264);
        int botY=pad+topH+gap;
        int botH=h-botY-pad;
        int speechX=pad+speakerW+gap;
        int speechW=w-speechX-pad;
        int leftBotW=w-pad*2-rightW-gap;

        // Top-left: Speaker portrait + amber name + profile
        var speakerPanel=StoneUi.Panel(stage,pad,pad,speakerW,topH,inset:false,brass:true);
        var portraitWell=StoneUi.Well(speakerPanel,14,14,102,110);
        if (portrait!=null)
            Picture(portraitWell,portrait,4,4,94,102);
        var nameLbl=StoneUi.Heading(speakerPanel,title,124,14,speakerW-136,48,title.Length<=12 ? 15 : 12,StoneUi.Amber,translate:false);
        nameLbl.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        nameLbl.ClipText=false;
        nameLbl.VerticalAlignment=VerticalAlignment.Top;
        StoneUi.Rule(speakerPanel,14,132,speakerW-28);
        var profWell=StoneUi.Well(speakerPanel,14,140,speakerW-28,topH-154);
        StoneUi.Body(profWell,_dialogue.Profile(_speaker),10,8,speakerW-48,topH-170,12,StoneUi.Muted,translate:false);

        // Top-right: Scrollable dialogue speech panel (+ story primary prompt bar when relevant)
        var speechPanel=StoneUi.Panel(stage,speechX,pad,speechW,topH,inset:false,brass:true);
        bool hasStoryAction=!choosing && (confirmDismiss || action!="Farewell" && action!="Leave" || _pendingReply?.TakeItems==true);
        int wellH=hasStoryAction ? topH-74 : topH-28;
        var speechWell=StoneUi.Well(speechPanel,14,14,speechW-28,wellH);
        _scroll=Put(speechWell,new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled },12,10,speechW-52,wellH-20);
        StoneUi.StyleScrollBar(_scroll);
        var body=new Label
        {
            Text=GameText.T(words),
            AutowrapMode=TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal=SizeFlags.ExpandFill,
            MouseFilter=MouseFilterEnum.Pass
        };
        body.AddThemeFontSizeOverride("font_size",14);
        body.AddThemeColorOverride("font_color",StoneUi.Ivory);
        body.AddThemeConstantOverride("line_spacing",3);
        _scroll.AddChild(body);

        if (confirmDismiss)
        {
            string cancelLabel=GameText.T("Cancel   Esc");
            string dismissLabel=GameText.T("Dismiss")+"   ↵";
            int maxHalf=(speechW-38)/2;
            int cancelW=Math.Clamp(cancelLabel.Length*9+40,154,maxHalf);
            int dismissW=Math.Clamp(dismissLabel.Length*9+46,154,maxHalf);
            int dismissX=speechW-14-dismissW;
            int cancelX=dismissX-10-cancelW;
            StoneUi.BarButton(speechPanel,cancelLabel,cancelX,topH-50,cancelW,36,CancelDismiss,
                name:"ConversationCancel",translate:false);
            StoneUi.BarButton(speechPanel,dismissLabel,dismissX,topH-50,dismissW,36,next,
                name:"ConversationPrimary",danger:true,translate:false);
        }
        else if (hasStoryAction)
        {
            string cleanAction=GameText.T(action).Replace("„","\"").Replace("“","\"").Replace("”","\"");
            int bw=Math.Clamp(cleanAction.Length*9+58,164,speechW-28);
            StoneUi.BarButton(speechPanel,cleanAction+"   ↵",speechW-14-bw,topH-50,bw,36,next,
                name:"ConversationPrimary",accent:true,translate:false);
        }

        // Bottom-left: Dictionary / Companion Backpack (Give/Show) / Gold & Rations Transfer / Dismiss Confirmation
        var botLeftPanel=StoneUi.Panel(stage,pad,botY,leftBotW,botH,inset:false,brass:true);
        if (choosing && !transferring) botLeftPanel.AmberGlow=true;

        if (confirmDismiss)
        {
            StoneUi.Heading(botLeftPanel,"Dismiss companion?",18,16,leftBotW-36,24,14,StoneUi.Amber);
            StoneUi.Rule(botLeftPanel,18,44,leftBotW-36);
            StoneUi.Body(botLeftPanel,GameText.F($"Confirm to dismiss {title} from the party, or cancel to keep travelling together."),
                18,58,leftBotW-36,80,13,StoneUi.Ivory,translate:false);
        }
        else if (!leaving && !choosing)
            DictionaryPanel(botLeftPanel,leftBotW,botH);
        else if (transferring)
            CompanionTransferPanel(botLeftPanel,leftBotW,botH,_itemVerb=="TransferGold",()=>Redraw(_itemVerb));
        else if (choosing)
        {
            var ownerDesc=Journal.Party.Describe(_offerMember);
            string modeCaption=_itemVerb=="GiveItem" ? GameText.T("Select an item to give") : GameText.T("Select an item to show");
            StoneUi.Heading(botLeftPanel,GameText.F($"{ownerDesc.Title} · Backpack"),16,12,leftBotW-220,22,13,StoneUi.Amber,translate:false);
            StoneUi.Body(botLeftPanel,modeCaption,leftBotW-210,14,194,20,12,StoneUi.Sage,wrap:false,translate:false,align:HorizontalAlignment.Right);
            StoneUi.Rule(botLeftPanel,16,38,leftBotW-32);

            int gridX=16, gridY=46;
            const int scrollW=20, cellGap=6;
            int availW=leftBotW-32-scrollW-8;
            int cellW=Math.Clamp((availW-cellGap*5)/6,56,78);
            int cellH=Math.Clamp((botH-92-cellGap)/2,68,86);
            int gridStartX=gridX+Math.Max(0,(availW-(cellW*6+cellGap*5))/2);

            var footLbl=StoneUi.Body(botLeftPanel,GameText.T("Click any portrait on the left to browse their backpack."),
                16,botH-28,leftBotW-32,20,12,StoneUi.Muted,wrap:false,translate:false);

            var slots=Journal.Vitals.ReadSlots(_offerMember);
            for (int i=0;i<12;i++)
            {
                int index=_itemRow*6+i;
                var s=slots[index];
                int cx=gridStartX+(i%6)*(cellW+cellGap);
                int cy=gridY+(i/6)*(cellH+cellGap);
                int captured=index;
                var cell=StoneUi.ItemCell(
                    botLeftPanel,s,cx,cy,cellW,cellH,"Offer"+index,InventorySurface.NameOf(s),
                    selected:false,
                    onSelect:()=>OfferItem(captured),
                    onScroll:delta=>Redraw(_itemVerb,Math.Clamp(_itemRow+delta,0,2)),
                    eligible:!s.Empty && !s.Immovable,
                    dimmed:!s.Empty && s.Immovable,
                    onHoverEnter:()=>{ if (!s.Empty) footLbl.Text=Items.Get(s.Id).Title; },
                    onHoverExit:()=>footLbl.Text=GameText.T("Click any portrait on the left to browse their backpack."));
                cell.Disabled=s.Empty || s.Immovable;
            }
            StoneUi.ScrollBar(botLeftPanel,leftBotW-14-scrollW,gridY,cellH*2+cellGap,_itemRow,2,
                delta=>Redraw(_itemVerb,Math.Clamp(_itemRow+delta,0,2)));
        }
        else
        {
            StoneUi.Heading(botLeftPanel,"Conversation ended",18,16,leftBotW-36,24,14,StoneUi.Amber);
            StoneUi.Rule(botLeftPanel,18,44,leftBotW-36);
            StoneUi.Body(botLeftPanel,"Press Enter or click Exit to return to your journey.",18,58,leftBotW-36,60,13,StoneUi.Muted);
        }

        // Bottom-right: Original 3x3 Icon-Only Dusk Stone Action Grid (NO text underneath icons!)
        var gridPanel=StoneUi.Panel(stage,pad+leftBotW+gap,botY,rightW,botH,inset:false,brass:true);
        int innerGridH=Math.Min(botH-24,210);
        int innerGridY=(botH-innerGridH)/2;
        var tiles=new StoneTileSpec?[9];

        bool canAct=!leaving && page!="party-reply";
        bool empty=Journal.Party.Members.All(id=>Journal.Vitals.ReadSlots(id).All(i=>i.Empty || i.Immovable));
        var purse=Journal.Inventory.Purse(SelectedMemberId);
        int availableGold=InventoryState.UseGlobalFunds ? Journal.Inventory.Gold : purse.Gold;
        int availableFood=InventoryState.UseGlobalFunds ? Journal.Inventory.Food : purse.Food;

        if (canAct)
        {
            // (0,0) Give item
            tiles[0]=new StoneTileSpec(StoneUi.UiIcon("give"),"Give item",()=>Redraw("GiveItem"),
                Name:"GiveItem",Active:_itemVerb=="GiveItem",Disabled:empty);
            // (0,1) Show item
            tiles[1]=new StoneTileSpec(StoneUi.UiIcon("show"),"Show item",()=>Redraw("ShowItem"),
                Name:"ShowItem",Active:_itemVerb=="ShowItem",Disabled:empty);
        }

        // (0,2) Farewell / Leave (on dismissal confirmation, safely cancels without dismissing)
        tiles[2]=new StoneTileSpec(StoneUi.UiIcon("exit"),confirmDismiss ? "Cancel" : leaving ? "Leave" : "Farewell",
            confirmDismiss ? CancelDismiss : leaving ? next : Farewell,Name:"Leave",Shortcut:"Esc");

        if (canAct)
        {
            if (_speaker<0 && Journal.Party.Contains(-_speaker))
            {
                void OpenTransfer(string mode,int defaultQty)
                {
                    int target=-_speaker;
                    bool isGold=mode=="TransferGold";
                    int Has(int id)=>isGold ? Journal.Inventory.Purse(id).Gold : Journal.Inventory.Purse(id).Food;
                    _offerMember=SelectedMemberId!=target && Has(SelectedMemberId)>0 ? SelectedMemberId
                        : Journal.Party.Members.FirstOrDefault(id=>id!=target && Has(id)>0,
                            SelectedMemberId!=target ? SelectedMemberId : Journal.Party.Members.FirstOrDefault(id=>id!=target,1));
                    _transferAmount=defaultQty;
                    _transferStatus="";
                    Redraw(mode);
                }
                // (1,0) Companion Transfer Gold
                tiles[3]=new StoneTileSpec(StoneUi.UiIcon("gold"),"Gold",()=>OpenTransfer("TransferGold",10),
                    Name:"CompanionTransferGold",Active:_itemVerb=="TransferGold",
                    DisplayHoverOverride:GameText.T("Transfer gold with companion"));
                // (1,1) Companion Transfer Rations
                tiles[4]=new StoneTileSpec(StoneUi.UiIcon("rations"),"Food",()=>OpenTransfer("TransferFood",1),
                    Name:"CompanionTransferFood",Active:_itemVerb=="TransferFood",
                    DisplayHoverOverride:GameText.T("Transfer rations with companion"));
            }
            else
            {
                int goldPrice=_dialogue.OfferPrice(_speaker,"GiveGold");
                if (goldPrice>0)
                {
                    tiles[3]=new StoneTileSpec(StoneUi.UiIcon("gold"),"GiveGold",()=>
                    {
                        AcknowledgeReply();
                        PresentReply("item-reply",ResolveReply("GiveGold",goldPrice),"Farewell",Farewell);
                    },Name:"GiveGold",Disabled:availableGold<goldPrice,
                        DisplayHoverOverride:GameText.F($"Offer {goldPrice:N0} {GameText.T("gold")}"));
                }
                int foodPrice=_dialogue.OfferPrice(_speaker,"GiveFood");
                if (foodPrice>0)
                {
                    tiles[4]=new StoneTileSpec(StoneUi.UiIcon("rations"),"GiveFood",()=>
                    {
                        AcknowledgeReply();
                        PresentReply("item-reply",ResolveReply("GiveFood",foodPrice),"Farewell",Farewell);
                    },Name:"GiveFood",Disabled:availableFood<foodPrice,
                        DisplayHoverOverride:GameText.F($"Offer {foodPrice:N0} {GameText.T("food")}"));
                }
            }

            if (_speaker<0)
            {
                string joinLabel=Journal.Party.Contains(-_speaker) ? "Ask to leave" : "Ask to join";
                // (1,2) Join / Leave Party
                tiles[5]=new StoneTileSpec(StoneUi.QuickIcon("formation"),joinLabel,MembershipChoice,
                    Name:"JoinLeave");
            }
        }

        if (!leaving && !confirmDismiss)
        {
            // (2,0) Dictionary / Word list
            tiles[6]=new StoneTileSpec(StoneUi.UiIcon("wordlist"),"Dictionary",()=>Redraw(""),
                Name:"WordList",Active:!choosing);
        }

        StoneUi.Grid3x3(gridPanel,12,innerGridY,rightW-24,innerGridH,tiles,hover);

        if (choosing)
        {
            _primary=()=>Redraw("");
            _subEscape=()=>{ Redraw(""); return true; };
        }
    }

    private void CompanionTransferPanel(Control panel,int w,int h,bool gold,Action refresh)
    {
        int companionId=-_speaker;
        int partnerId=_offerMember!=companionId && Journal.Party.Contains(_offerMember)
            ? _offerMember : Journal.Party.Members.FirstOrDefault(id=>id!=companionId,1);
        _offerMember=partnerId;

        string kind=GameText.T(gold ? "gold" : "rations");
        string iconName=gold ? "gold" : "rations";
        var pack=Journal.Inventory;
        var partnerPurse=pack.Purse(partnerId);
        var compPurse=pack.Purse(companionId);
        int partnerVal=gold ? partnerPurse.Gold : partnerPurse.Food;
        int compVal=gold ? compPurse.Gold : compPurse.Food;
        string partnerName=Journal.Party.Describe(partnerId).Title;
        string compName=Journal.Party.Describe(companionId).Title;

        StoneUi.Heading(panel,gold ? "Transfer gold" : "Transfer food",16,12,w-240,22,13,StoneUi.Amber);
        StoneUi.Body(panel,GameText.F($"Select partner on the left"),w-226,14,210,20,12,StoneUi.Muted,wrap:false,translate:false,align:HorizontalAlignment.Right);
        StoneUi.Rule(panel,16,38,w-32);

        // Partner <-> Companion balance summary with colored icons
        var summaryWell=StoneUi.Well(panel,16,46,w-32,48);
        int wellW=w-32;
        int chipW=96;
        StoneUi.CounterChip(summaryWell,iconName,partnerVal,8,9,chipW,30,gold ? StoneUi.Ivory : StoneUi.Sage);
        StoneUi.CounterChip(summaryWell,iconName,compVal,wellW-chipW-8,9,chipW,30,gold ? StoneUi.Ivory : StoneUi.Sage);
        int midX=chipW+14, midW=Math.Max(120,wellW-(chipW+14)*2);
        var sumLbl=StoneUi.Body(summaryWell,$"{partnerName} ({partnerVal})  ↔  {compName} ({compVal})",
            midX,8,midW,32,12,StoneUi.Ivory,wrap:true,translate:false,align:HorizontalAlignment.Center,valign:VerticalAlignment.Center);
        sumLbl.Name="TransferSummary";

        int maxAmt=Math.Max(1,Math.Max(partnerVal,compVal));
        _transferAmount=Math.Clamp(_transferAmount,1,Math.Max(1,Math.Min(65535,maxAmt)));
        void Step(int delta) { _transferAmount=Math.Clamp(_transferAmount+delta,1,65535); _transferStatus=""; refresh(); }
        void SetTransfer(int value) { _transferAmount=Math.Clamp(value,1,65535); _transferStatus=""; refresh(); }
        static void BindRightClick(Button btn,Action onRight)
        {
            btn.GuiInput+=ev=>
            {
                if (btn.Disabled || ev is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
                btn.AcceptEvent();
                onRight();
            };
        }
        int big=gold ? 100 : 10, small=gold ? 10 : 1;

        int stepY=104;
        int totalStepW=w-32;
        int bW=Math.Clamp((totalStepW-116)/5,52,74);
        int x=16;
        var bigDown=StoneUi.BarButton(panel,$"-{big}",x,stepY,bW,32,()=>Step(-big),name:"TransferAmountBigDown",tip:"Decrease (Right-click: 1)",translate:false); x+=bW+6;
        var smallDown=StoneUi.BarButton(panel,$"-{small}",x,stepY,bW,32,()=>Step(-small),name:"TransferAmountDown",tip:"Decrease (Right-click: 1)",translate:false); x+=bW+6;
        BindRightClick(bigDown,()=>SetTransfer(1));
        BindRightClick(smallDown,()=>SetTransfer(1));
        int amtW=Math.Max(78,totalStepW-bW*5-30);
        var amtWell=StoneUi.Well(panel,x,stepY,amtW,32);
        var amtLbl=StoneUi.Heading(amtWell,_transferAmount.ToString(),4,0,amtW-8,32,14,StoneUi.Amber,HorizontalAlignment.Center,translate:false);
        amtLbl.Name="TransferAmount";
        x+=amtW+6;
        var smallUp=StoneUi.BarButton(panel,$"+{small}",x,stepY,bW,32,()=>Step(small),name:"TransferAmountUp",tip:"Increase (Right-click: Max)",translate:false); x+=bW+6;
        var bigUp=StoneUi.BarButton(panel,$"+{big}",x,stepY,bW,32,()=>Step(big),name:"TransferAmountBigUp",tip:"Increase (Right-click: Max)",translate:false); x+=bW+6;
        BindRightClick(smallUp,()=>SetTransfer(maxAmt));
        BindRightClick(bigUp,()=>SetTransfer(maxAmt));
        StoneUi.BarButton(panel,"Max",x,stepY,Math.Max(bW,w-16-x),32,()=>SetTransfer(maxAmt),name:"TransferAmountMax",translate:false);

        void MoveFunds(int fromId,int toId)
        {
            var srcP=pack.Purse(fromId);
            var dstP=pack.Purse(toId);
            int avail=gold ? srcP.Gold : srcP.Food;
            int dstHave=gold ? dstP.Gold : dstP.Food;
            int unitW=gold ? Items.GoldWeight : Items.FoodWeight;
            var dstInv=Journal.Vitals.InventoryFor(toId);
            int maxByWeight=unitW<=0 ? avail : Math.Max(0,dstInv.WeightLimit-dstInv.CarriedWeight)/unitW;
            int qty=Math.Min(_transferAmount,Math.Min(avail,Math.Min(ushort.MaxValue-dstHave,maxByWeight)));
            if (qty<=0)
            {
                _transferStatus=avail==0 ? GameText.T(gold ? "There is not enough gold." : "There is not enough food.")
                    : GameText.F($"{Journal.Party.Describe(toId).Title} cannot carry that weight.");
                refresh();
                return;
            }
            pack.SetPurse(fromId,gold ? srcP with {Gold=srcP.Gold-qty} : srcP with {Food=srcP.Food-qty});
            pack.SetPurse(toId,gold ? dstP with {Gold=dstP.Gold+qty} : dstP with {Food=dstP.Food+qty});
            _transferStatus=GameText.F($"Transferred {qty} {kind} to {Journal.Party.Describe(toId).Title}.");
            RefreshParty();
            refresh();
        }

        int btnY=148;
        int halfW=(w-40)/2;
        StoneUi.BarButton(panel,GameText.F($"Give {compName}"),16,btnY,halfW,38,()=>MoveFunds(partnerId,companionId),
            name:"TransferGive",disabled:partnerVal==0,accent:true,translate:false);
        StoneUi.BarButton(panel,GameText.F($"Take from {compName}"),24+halfW,btnY,halfW,38,()=>MoveFunds(companionId,partnerId),
            name:"TransferTake",disabled:compVal==0,translate:false);

        if (_transferStatus.Length>0)
            StoneUi.Body(panel,_transferStatus,16,btnY+48,w-32,h-btnY-58,13,StoneUi.Good,translate:false);
    }

    private void DictionaryPanel(Control panel,int w,int h)
    {
        StoneUi.Heading(panel,"Dictionary",16,12,w-32,22,13,StoneUi.Amber);
        StoneUi.Rule(panel,16,38,w-32);
        var wordsWell=StoneUi.Well(panel,16,46,w-32,h-104);
        var scroller=Put(wordsWell,new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled },10,8,w-52,h-120);
        StoneUi.StyleScrollBar(scroller);
        var list=new HFlowContainer { SizeFlagsHorizontal=SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("h_separation",10);
        list.AddThemeConstantOverride("v_separation",4);
        scroller.AddChild(list);
        foreach (var id in Journal.KnownWords.Concat(_mentioned).Distinct().OrderBy(i=>_dialogue.Word(i),StringComparer.Create(GameText.Culture,true)))
        {
            string word=_dialogue.Word(id);
            if (word.Length==0) continue;
            var button=new Button
            {
                Text=word,
                Alignment=HorizontalAlignment.Left,
                Flat=true,
                MouseDefaultCursorShape=CursorShape.PointingHand,
                FocusMode=FocusModeEnum.All
            };
            button.AddThemeFontSizeOverride("font_size",13);
            button.AddThemeColorOverride("font_color",_mentioned.Contains(id) ? StoneUi.Amber : StoneUi.Ivory);
            button.AddThemeColorOverride("font_hover_color",StoneUi.Amber);
            button.Pressed+=()=>SayKeyword(id);
            list.AddChild(button);
        }
        var entry=Put(panel,new LineEdit { PlaceholderText=GameText.T("Say a word…"), MaxLength=60 },16,h-48,w-32,34);
        StoneUi.StyleLineEdit(entry,13);
        entry.TextSubmitted+=word=>{ if (!string.IsNullOrWhiteSpace(word)) SayKeyword(_dialogue.WordId(word) ?? -1); };
    }

    private void ClosePage()
    {
        if (_returnToDefeat && Page=="options") { _returnToDefeat=false; ShowCombatDefeat(); return; }
        if (CombatActive && Page is "options" or "console" or "inventory" or "character-sheet") { SyncAllCombatInventories(); DrawCombat(); return; }
        var afterLoot=Page=="battle-loot" ? _leaveLoot:null;
        if(Page=="battle-loot") _leaveLoot=null;
        var passage=_pendingReply is { LeavesParty: true } ? null : _pendingReply?.Passage;
        if (_pendingReply!=null) AcknowledgeReply();
        RemoveOverlay();
        _pendingReply = null;
        Page = "";
        _inPartyMenu=false;
        _menuButton.Visible=true;
        UpdateQuickMenuVisibility();
        House.InputEnabled = AtHouse && !_awaitNeutral;
        UpdatePointer();
        UpdateWorldViewportRendering();
        UpdateWorldLight();
        ApplyFrameRateCap();
        FinishStoryWindow();
        if (passage!=null && GoTo(passage.MapId,passage.Cell,passage.Facing)) TryStoryStep(passage.MapId,passage.Cell);
        afterLoot?.Invoke();
        TryShowPendingLevelUps();
    }

    private void RemoveOverlay(bool refreshParty = true)
    {
        KeybindCapture.Cancel();
        bool wasStone = _stoneFullScreen;
        if (_veil != null) { _veil.Hide(); _veil.QueueFree(); }
        _pickingTalkTarget=false;
        _stoneFullScreen=false;
        _railPick=null;
        _railDropItem=null;
        _railDimReason=null;
        _railActiveOverride=null;
        _lootSheet=null;
        _inventorySheet=null;
        _quitConfirmModal=null;
        _veil = null; _overlay = null; _scroll = null; _primary = null; _subEscape = null;
        if (wasStone)
        {
            UpdateWorldViewportRendering();
            if (refreshParty) RefreshParty();
        }
    }
}

