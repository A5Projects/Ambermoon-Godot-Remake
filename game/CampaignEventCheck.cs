using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class RouteCheck
{
    async Task CheckCampaignEvents()
    {
        var g=_game;
        var q=g.Journal;
        var dialogue=new Dialogue();
        int purse=q.Inventory.Gold;
        q.Inventory.TryGiveGold(15000);
        var poor=dialogue.Resolve(q,29,"GiveGold",9999);
        poor.Acknowledge();
        Check(q.Inventory.Gold==purse+15000 && !q.Inventory.HasItem(158),"Matthias rejects an insufficient offer");
        var harp=dialogue.Resolve(q,29,"GiveGold",12000);
        Check(q.Inventory.Gold==purse+15000 && !q.Inventory.HasItem(158),"The unreplied offer leaves the journey unchanged");
        harp.Acknowledge(); harp.Acknowledge();
        Check(q.Inventory.Gold==purse+5000 && q.Inventory.CountItem(158)==1,"Matthias exchanges exactly 10,000 gold for one elven harp, once");
        Check(!dialogue.SharesLanguage(q,31) && dialogue.SharesLanguage(q,32),"S’Riel can greet the newcomer; S’Reli speaks Moragian");
        var welcome=dialogue.Resolve(q,32,"Talk");
        welcome.Acknowledge();
        Check(dialogue.SharesLanguage(q,31) && q.Variable(222) && welcome.Passage?.MapId==444,
            "S’Riel teaches Moragian and sends the party to the original landing");
        var lizard=dialogue.Resolve(q,31,"GiveGold",5000);
        lizard.Acknowledge();
        Check(q.Inventory.Gold==purse && q.Variable(214) && q.Travel.At(522,29,38)?.Type=="SandLizard",
            "S’Reli places the purchased sand lizard at the original Morag coordinates");
        Checkpoint.Save(g);
        q.Inventory.RemoveScriptedItems(158,1);
        await Tap(Key.F9);
        Check(q.Inventory.CountItem(158)==1 && q.Inventory.Gold==purse && q.Travel.At(522,29,38)?.Type=="SandLizard",
            "The harp, gold, trade flag and parked transport survive reloading");
        Check(g.GoTo(325,new(13,36),0),"Reach the Forest Moon tree door");
        async Task Answer(string word)
        {
            await Tap(Key.Space);
            Check(g.Page=="map-question","The tree accepts a spoken word");
            var input=g.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Single(c=>c.IsVisibleInTree());
            input.Text=word;
            input.EmitSignal(LineEdit.SignalName.TextSubmitted,word);
            await Frames(2);
            Check(g.Page=="map-story","The tree answers inside the original event chain");
            await Tap(Key.Enter);
        }
        await Answer("Wine");
        Check(g.MapId==325,"A wrong word leaves the party outside");
        await Answer("sChNiSm");
        Check(g.MapId==346,"The password opens the tree and reaches its authored destination");
        while(g.Page=="map-story") await Tap(Key.Enter);

        // These paths cover an item gesture, a native transition and a different moon's map packet.
        var ladder=new Vector2I(15,5);
        Check(Enumerable.Range(0,4).Any(d=>g.GoTo(350,ladder-WorldAtlas.Neighbor(d),d)),"Approach the levitation shaft");
        q.Inventory.TryGiveItem(144,1,out _);
        await Tap(Key.Space);
        Check(g.MapId==349,"The original climbing item takes the party up the shaft");
        var mechanism=new Vector2I(9,16);
        Check(Enumerable.Range(0,4).Any(d=>g.GoTo(369,mechanism-WorldAtlas.Neighbor(d),d)),"Approach the Antique Area mechanism");
        foreach (var number in new[]{"99","100"})
        {
            await Tap(Key.Space);
            Check(g.Page=="map-question","The mechanism asks for a number");
            var input=g.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Single(c=>c.IsVisibleInTree());
            input.EmitSignal(LineEdit.SignalName.TextSubmitted,number);
            await Frames(2);
            Check(q.Events.EventDisabled(369,3)==(number=="100"),"Only the correct number operates the mechanism");
        }
        Check(q.Events.Front(369,mechanism,103)==104,"The answer changes the native mechanism tile");
    }
}
