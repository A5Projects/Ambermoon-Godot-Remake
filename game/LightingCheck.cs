using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;

public partial class RouteCheck
{
    void SetLightingHour(int hour)
    {
        var q=_game.Journal;
        q.Party.Elapsed+=8*((288+hour*12-q.Party.TimeSlot)%288);
        _game.UpdateWorldLight();
    }

    void CheckPortableShaders()
    {
        var rx = new Regex(@"smoothstep\(\s*([+-]?(?:\d+\.?\d*|\.\d+))\s*,\s*([+-]?(?:\d+\.?\d*|\.\d+))\s*,", RegexOptions.Compiled);
        var sources = new (string Path, bool IsInclude)[]
        {
            ("res://art/town/daylight.gdshader", false),
            ("res://art/town/skyline.gdshader", false),
            ("res://art/town/hedge_cutout.gdshader", false),
            ("res://art/world/horizon.gdshader", false),
            ("res://art/world/billboard_lit.gdshader", false),
            ("res://art/world/ground.gdshader", false),
            ("res://art/world/lab_ground.gdshader", false),
            ("res://art/world/lab_wall.gdshader", false),
            ("res://art/world/overhead_light.gdshader", false),
            ("res://assets/cellar/pixel_surface.gdshader", false),
            ("res://assets/cellar/pixel_surface.gdshaderinc", true),
        };
        int checkedCalls = 0;
        var reversed = new List<string>();
        foreach (var (path, isInclude) in sources)
        {
            string? code = isInclude
                ? GD.Load<ShaderInclude>(path)?.Code
                : GD.Load<Shader>(path)?.Code;
            Check(!string.IsNullOrWhiteSpace(code), $"Shader resource loads cleanly: {path}");
            if (string.IsNullOrWhiteSpace(code)) continue;
            foreach (Match m in rx.Matches(code))
            {
                checkedCalls++;
                double edge0 = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                double edge1 = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                if (edge0 >= edge1)
                    reversed.Add($"{path}: {m.Value}");
            }
        }
        Check(checkedCalls >= 20 && reversed.Count == 0,
            $"All {checkedCalls} numeric smoothstep() calls across {sources.Length} shader resources use portable ascending bounds (reversed={reversed.Count}{(reversed.Count > 0 ? ": " + string.Join("; ", reversed) : "")}).");
    }

    async Task CheckLighting()
    {
        CheckPortableShaders();
        var g=_game;
        var q=g.Journal;
        g.SetProcess(false);
        async Task<double> Sample(string file,Viewport view)
        {
            g.UpdateWorldLight();
            if(!Rendered) return 0;
            using var image=await TownFrame(view);
            Check(image.SavePng(Path.Combine(_out,file+".png"))==Error.Ok,"Captured "+file);
            double sum=0; int count=0;
            for(int y=0;y<image.GetHeight();y+=4)
            for(int x=0;x<image.GetWidth();x+=4)
            {
                var p=image.GetPixel(x,y);
                sum+=(.2126*p.R+.7152*p.G+.0722*p.B)*255;
                count++;
            }
            return sum/count;
        }
        async Task Click(string name)
        {
            var control=g.FindChildren(name,"Control",true,false).OfType<Control>().Single(c=>c.IsVisibleInTree());
            var p=control.GetGlobalRect().GetCenter();
            foreach(bool down in new[]{true,false})
            {
                GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=down,Position=p,GlobalPosition=p},true);
                await Frames(1);
            }
            await Frames(1);
        }
        for(int mode=0;mode<2;mode++)
        {
            Check(g.GoTo(263),"Visit the Spannenberg gate.");
            SetLightingHour(12); double noon=await Sample($"town-{mode}-noon",g.Town!.GetViewport());
            Check(JourneyLight.Read(q,1).Day==1,"Midday reaches full daylight.");
            SetLightingHour(19); double dusk=await Sample($"town-{mode}-dusk",g.Town.GetViewport());
            SetLightingHour(23); double night=await Sample($"town-{mode}-night",g.Town.GetViewport());
            Check(JourneyLight.Read(q,1).Day==0,"Late evening reaches night.");
            if(Rendered) Check(noon>dusk+5 && dusk>night+3,$"Town brightness falls through dusk ({noon:F1}, {dusk:F1}, {night:F1}).");
            Check(g.GoTo(156,new(41,36)),"Visit the Lyramion shoreline.");
            q.ClearActiveBuffs();
            night=await Sample($"shore-{mode}-night",g.World!.GetViewport());
            if(Rendered)
            {
                using var nightImg=Image.LoadFromFile(Path.Combine(_out,$"shore-{mode}-night.png"));
                double edgeSum=0; int edgeCount=0;
                int w=nightImg.GetWidth(), h=nightImg.GetHeight();
                for(int y=h/8;y<h*7/8;y+=8)
                for(int x=w*3/4;x<w*15/16;x+=8)
                {
                    var p=nightImg.GetPixel(x,y);
                    edgeSum+=(.2126*p.R+.7152*p.G+.0722*p.B)*255;
                    edgeCount++;
                }
                double edgeLuma=edgeSum/Math.Max(1,edgeCount);
                Check(edgeLuma<8.0,$"2D overworld night outer terrain stays basically black ({edgeLuma:F1}).");
            }
            q.ActivateLightSpell(34);
            double nightLit=await Sample($"shore-{mode}-night-lit",g.World.GetViewport());
            if(Rendered) Check(nightLit>night+1.5,$"Activating a light widens the 2D night circle ({night:F1} to {nightLit:F1}).");
            q.ClearActiveBuffs();
            SetLightingHour(12); noon=await Sample($"shore-{mode}-noon",g.World.GetViewport());
            if(Rendered) Check(noon>night*1.6,$"2D outdoor daylight changes terrain brightness ({night:F1} to {noon:F1}).");
            Check(g.GoTo(407),"Visit the overhead Weapons Chamber dungeon.");
            q.ClearActiveBuffs(); double dark=await Sample($"chamber-{mode}-dark",g.World.GetViewport());
            q.ActivateLightSpell(34); double light=await Sample($"chamber-{mode}-lit",g.World.GetViewport());
            if(Rendered) Check(light>dark+.4,$"The overhead lantern illuminates the party's surroundings ({dark:F1} to {light:F1}).");
            q.ClearActiveBuffs();
            await Tap(Key.B);
        }
        Check(g.GoTo(285),"Visit Burnville through the shared 3D world renderer.");
        SetLightingHour(12); double townDay=await Sample("burnville-noon",g.World!.GetViewport());
        SetLightingHour(23); double townNight=await Sample("burnville-night",g.World.GetViewport());
        if(Rendered) Check(townDay>townNight*1.6,"Other first-person towns follow the same clock as Spannenberg.");
        Check(g.GoTo(258,new(7,14),0),"Stand by the fire in Grandfather’s House.");
        var houseShader=(ShaderMaterial)House.Material;
        Check(houseShader.GetShaderParameter("fire_count").AsInt32()>0,"The house places pools of warm light at painted candle and hearth positions.");
        SetLightingHour(12); double houseDay=await Sample("house-noon",House.GetViewport());
        SetLightingHour(23); double houseNight=await Sample("house-night",House.GetViewport());
        if(Rendered) Check(Math.Abs(houseDay-houseNight)<1,"Grandfather’s lit house stays at indoor brightness overnight.");
        Check(g.GoTo(259),"Enter Grandfather’s cellar.");
        double off=await Sample("cellar-dark",g.Cellar.GetViewport());
        var eye=g.Cellar.GetNode<Camera3D>("Eye");
        var lamp=eye.GetNode<OmniLight3D>("PartyLight");
        Check(!lamp.Visible,"An unlit party enters the cellar without a light source.");
        q.Inventory.TryGiveItem(130,2,out _);
        await Tap(Key.I); await Click("Bag0"); await Click("LightItem"); await Tap(Key.Escape);
        double flame=await Sample("cellar-torch",g.Cellar.GetViewport());
        Check(lamp.Visible && q.Inventory.CountItem(130)==1 && q.BuffLevel(0)==1,"Lighting an actual torch consumes one and illuminates the cellar.");
        Check(Math.Abs(q.BuffExpiry[0]-q.Party.Elapsed-30*8)<.01,"The torch lasts 30 original five-minute slots.");
        var pos=lamp.GlobalPosition;
        var turn=g.Cellar.Heading;
        g.Cellar.Step(Vector2.Right,0,.2);
        g.Cellar.Look(.4f);
        Check(lamp.GlobalPosition!=pos && g.Cellar.Heading!=turn,"The carried light follows the moving camera.");
        if(Rendered) Check(flame>off+4,$"Cellar brightness responds to the torch ({off:F1} to {flame:F1}).");
        q.Party.Elapsed=q.BuffExpiry[0]; g.UpdateWorldLight();
        Check(!lamp.Visible,"The flame goes out after its saved duration expires.");
        q.Inventory.TryGiveItem(243,1,out _);
        int index=Array.FindIndex(q.Inventory.Bag,s=>s.Id==243);
        int charges=q.Inventory.Bag[index].Charges;
        await Tap(Key.I); await Click("Bag"+index); await Click("UseItem"); await Tap(Key.Escape);
        g.UpdateWorldLight();
        Check(lamp.Visible && q.BuffLevel(0)==2 && q.Inventory.Bag[index].Charges==charges-1,"Lighting the lantern spends one charge for a wider pool.");
        if(Rendered) await CheckLanternCeiling(lamp);
        Checkpoint.Save(g); q.ClearActiveBuffs();
        Check(Checkpoint.Read()!.Apply(g) && q.BuffLevel(0)==2,"Reload restores the remaining light spell.");
        q.ClearActiveBuffs();
        Check(g.GoTo(279),"Enter Sylph Cave.");
        var street=g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
        var fires=street.GetChildren().OfType<OmniLight3D>().ToArray();
        Check(fires.Length==2,"The two visible campfires in Sylph Cave supply local lights.");
        var source=fires[0];
        var fireCell=(Vector2I)new Vector2(source.Position.X,source.Position.Z).Floor();
        foreach(var d in new[]{Vector2I.Down,Vector2I.Up,Vector2I.Left,Vector2I.Right})
            if(g.GoTo(279,fireCell+d,WorldAtlas.Direction(d==Vector2I.Down?"Up":d==Vector2I.Up?"Down":d==Vector2I.Left?"Right":"Left"))) break;
        await Sample("sylph-cave-fire",g.World.GetViewport());
        float e=source.LightEnergy; q.Party.Elapsed+=.3; g.UpdateWorldLight();
        Check(source.Visible && Math.Abs(e-source.LightEnergy)>.0001f,"The map flame flickers independently of the party.");

        // Verify continuous candle/torch illumination without pop-in across Old Crypt, Baron's Palace & Old Cave.
        Check(g.GoTo(283),"Enter Old Crypt (candle & torch hall).");
        var cryptLab=g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
        var cryptEnv=cryptLab.GetChildren().OfType<Camera3D>().Single().Environment;
        var cryptFires=cryptLab.GetChildren().OfType<OmniLight3D>().ToArray();
        Check(cryptFires.Length>=20 && cryptFires.All(f=>f.Visible && f.DistanceFadeEnabled),
            $"All {cryptFires.Length} Old Crypt candle/torch lights stay continuously active with smooth distance fade (zero 5-light pop-in).");
        Check(cryptEnv.SdfgiEnabled && !cryptEnv.SdfgiReadSkyLight && cryptEnv.SdfgiBounceFeedback<=0.5f && cryptEnv.BackgroundColor==Colors.Black,
            "Fixture-lit dark dungeon (Old Crypt) runs SDFGI with SdfgiReadSkyLight=false, bounce<=0.50, and black background.");
        await Sample("old-crypt-candles",g.World.GetViewport());

        Check(g.GoTo(427),"Enter The Baron's Palace (chandeliers & candles).");
        var palaceLab=g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
        var palaceFires=palaceLab.GetChildren().OfType<OmniLight3D>().ToArray();
        Check(palaceFires.Length>=8 && palaceFires.All(f=>f.Visible && f.DistanceFadeEnabled),
            $"All {palaceFires.Length} Baron's Palace chandelier & candle lights stay continuously active.");
        await Sample("barons-palace-chandeliers",g.World.GetViewport());

        Check(SceneLighting.GetFlameSpec("textures/p06/object151.png")==null
            && SceneLighting.GetFlameSpec("textures/p06/object093.png")==null
            && SceneLighting.GetFlameSpec("textures/p06/object094.png")==null
            && SceneLighting.GetFlameSpec("textures/p06/object095.png")==null,
            "Hanging cave ceiling bats (object093..095, object151) are never treated as light sources.");
        Check(SceneLighting.GetFlameSpec("textures/p06/object141.png")!=null
            && SceneLighting.GetFlameSpec("textures/p06/object061.png")!=null,
            "Real cave campfires (object141) and braziers (object061) remain warm light sources.");

        Check(g.GoTo(260),"Enter Old Cave (ceiling bats must NOT emit light).");
        var caveLab=g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
        var caveFires=caveLab.GetChildren().OfType<OmniLight3D>().ToArray();
        Check(caveFires.Length==0,
            $"Old Cave ceiling bats emit zero fixture lights (found {caveFires.Length}).");
        q.ActivateLightSpell(34);
        await Sample("old-cave-bats",g.World.GetViewport());
        q.ClearActiveBuffs();

        Check(g.GoTo(280),"Enter Orc Cave (9 burning braziers & campfires).");
        var orcLab=g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
        var orcFires=orcLab.GetChildren().OfType<OmniLight3D>().ToArray();
        Check(orcFires.Length==9 && orcFires.All(f=>f.Visible && f.DistanceFadeEnabled),
            $"All {orcFires.Length} Orc Cave braziers & campfires cast warm firelight.");
        var orcFireCell=(Vector2I)new Vector2(orcFires[0].Position.X,orcFires[0].Position.Z).Floor();
        foreach(var d in new[]{Vector2I.Down,Vector2I.Up,Vector2I.Left,Vector2I.Right})
            if(g.GoTo(280,orcFireCell+d,WorldAtlas.Direction(d==Vector2I.Down?"Up":d==Vector2I.Up?"Down":d==Vector2I.Left?"Right":"Left"))) break;
        await Sample("orc-cave-fires",g.World.GetViewport());

        Check(g.GoTo(346),"Enter Dorina's Cave (sandstone cave floor/ceiling).");
        await Sample("dorina-cave-floor",g.World.GetViewport());

        Check(g.GoTo(265),"Enter Rogue's Wine Cellar (verify Port's lab 1 surfaces preserved and dark dungeon SDFGI stays dark).");
        var wineLab=g.World!.GetChildren().OfType<WorldLabyrinth>().Single();
        var wineEnv=wineLab.GetChildren().OfType<Camera3D>().Single().Environment;
        if(!g.RestoredArtwork) await Tap(Key.B);
        SetLightingHour(12);
        bool prevGi=SceneLighting.DungeonGiEnabled;
        try
        {
            SceneLighting.DungeonGiEnabled=true;
            q.ClearActiveBuffs();
            g.UpdateWorldLight();
            if(Rendered) await Frames(12);
            double unlitModern=await Sample("wine-cellar-unlit-modern",g.World.GetViewport());
            var unlitRegions=Rendered ? MeasureWineCellarRegions("wine-cellar-unlit-modern") : default;
            GD.Print($"  Wine Cellar unlit Modern: overall={unlitModern:F1}, farWall={unlitRegions.FarWall:F1}, farCeil={unlitRegions.FarCeil:F1}, nearWall={unlitRegions.NearWall:F1}");

            q.ActivateLightSpell(34);
            g.UpdateWorldLight();
            if(Rendered) await Frames(45);
            double litModern=await Sample("wine-cellar-preserved",g.World.GetViewport());
            var litRegions=Rendered ? MeasureWineCellarRegions("wine-cellar-preserved") : default;
            GD.Print($"  Wine Cellar lit Modern (SDFGI 45f): overall={litModern:F1}, farWall={litRegions.FarWall:F1}, farCeil={litRegions.FarCeil:F1}, nearWall={litRegions.NearWall:F1}");

            await Tap(Key.B);
            Check(!wineEnv.SdfgiEnabled,"Toggling B to Classic immediately disables SDFGI in dark dungeons.");
            if(Rendered) await Frames(12);
            double litClassic=await Sample("wine-cellar-classic",g.World.GetViewport());
            var classicRegions=Rendered ? MeasureWineCellarRegions("wine-cellar-classic") : default;
            GD.Print($"  Wine Cellar lit Classic: overall={litClassic:F1}, farWall={classicRegions.FarWall:F1}, farCeil={classicRegions.FarCeil:F1}, nearWall={classicRegions.NearWall:F1}");

            await Tap(Key.B);
            Check(wineEnv.SdfgiEnabled && !wineEnv.SdfgiReadSkyLight,"Toggling B back to Modern immediately re-enables SDFGI with SdfgiReadSkyLight=false.");
            if(Rendered) await Frames(45);
            double afterBModern=await Sample("wine-cellar-modern-after-b",g.World.GetViewport());
            var afterBRegions=Rendered ? MeasureWineCellarRegions("wine-cellar-modern-after-b") : default;
            GD.Print($"  Wine Cellar lit Modern after B (SDFGI 45f): overall={afterBModern:F1}, farWall={afterBRegions.FarWall:F1}, farCeil={afterBRegions.FarCeil:F1}, nearWall={afterBRegions.NearWall:F1}");

            SceneLighting.DungeonGiEnabled=false;
            g.UpdateWorldLight();
            if(Rendered) await Frames(12);
            double stdModern=await Sample("wine-cellar-modern-standard",g.World.GetViewport());
            var stdRegions=Rendered ? MeasureWineCellarRegions("wine-cellar-modern-standard") : default;
            GD.Print($"  Wine Cellar lit Modern (Standard GI): overall={stdModern:F1}, farWall={stdRegions.FarWall:F1}, farCeil={stdRegions.FarCeil:F1}, nearWall={stdRegions.NearWall:F1}");
            Check(!wineEnv.SdfgiEnabled,"Standard Dungeon GI keeps SDFGI disabled.");

            SceneLighting.DungeonGiEnabled=true;
            g.UpdateWorldLight();
            Check(wineEnv.SdfgiEnabled,"High Dungeon GI activates SDFGI when lit in Modern mode.");
            Check(!wineEnv.SdfgiReadSkyLight,"Dark dungeon SDFGI disables SdfgiReadSkyLight so ceiling/background color cannot flood the room.");
            Check(wineEnv.SdfgiBounceFeedback<=0.5f,$"Dark dungeon SDFGI bounce feedback ({wineEnv.SdfgiBounceFeedback:F2}) stays <= 0.50.");
            Check(wineEnv.BackgroundColor==Colors.Black && wineEnv.BackgroundEnergyMultiplier==0f,
                $"Dark dungeon background stays black with zero sky energy (color={wineEnv.BackgroundColor.ToHtml()}, energy={wineEnv.BackgroundEnergyMultiplier:F2}).");
            if(Rendered)
            {
                Check(unlitModern<18.0 && unlitRegions.FarWall<12.0,
                    $"Unlit Wine Cellar at midday stays genuinely dark (overall={unlitModern:F1}, farWall={unlitRegions.FarWall:F1}).");
                Check(litRegions.FarWall<36.0 && afterBRegions.FarWall<36.0,
                    $"Converged Modern SDFGI Wine Cellar keeps distant walls dark instead of daylight-flooded (farWall={litRegions.FarWall:F1}, afterB={afterBRegions.FarWall:F1}, classic={classicRegions.FarWall:F1}).");
                Check(litRegions.FarWall<litRegions.NearWall*0.72 && afterBRegions.FarWall<afterBRegions.NearWall*0.72,
                    $"Modern Wine Cellar preserves torch falloff from near walls to distant walls (near={litRegions.NearWall:F1} -> far={litRegions.FarWall:F1}).");
                Check(afterBRegions.FarWall<classicRegions.FarWall+18.0 && stdRegions.FarWall<36.0,
                    $"Modern SDFGI and Standard GI distant darkness stay consistent with Classic (classic={classicRegions.FarWall:F1}, sdfgi={afterBRegions.FarWall:F1}, std={stdRegions.FarWall:F1}).");
            }
        }
        finally
        {
            SceneLighting.DungeonGiEnabled=prevGi;
            if(!g.RestoredArtwork) await Tap(Key.B);
            q.ClearActiveBuffs();
            g.UpdateWorldLight();
        }

        (double FarWall,double FarCeil,double NearWall) MeasureWineCellarRegions(string file)
        {
            using var img=Image.LoadFromFile(Path.Combine(_out,file+".png"));
            int w=img.GetWidth(), h=img.GetHeight();
            double Avg(double x0,double y0,double x1,double y1)
            {
                double sum=0; int count=0;
                for(int y=(int)(h*y0);y<(int)(h*y1);y+=2)
                for(int x=(int)(w*x0);x<(int)(w*x1);x+=2)
                {
                    var p=img.GetPixel(x,y);
                    sum+=(.2126*p.R+.7152*p.G+.0722*p.B)*255;
                    count++;
                }
                return sum/Math.Max(1,count);
            }
            double farWall=(Avg(0.31,0.38,0.42,0.47)+Avg(0.58,0.38,0.69,0.47))*0.5;
            double farCeil=Avg(0.36,0.22,0.36+0.28,0.34);
            double nearWall=(Avg(0.04,0.34,0.22,0.74)+Avg(0.78,0.34,0.96,0.74))*0.5;
            return (farWall,farCeil,nearWall);
        }

        g.SetProcess(true);
    }

    async Task CheckLanternCeiling(OmniLight3D lamp)
    {
        var cellar=_game.Cellar;
        var window=GetWindow();
        var mode=window.Mode;
        bool wasRedrawn=cellar.RestoredArtwork;
        Check(lamp.ShadowEnabled,"The lantern casts shadows in the cellar.");
        window.Mode=Window.ModeEnum.Maximized;
        await Frames(12);
        var view=cellar.GetViewport();
        foreach (bool redrawn in new[]{true,false})
        {
            if(cellar.RestoredArtwork!=redrawn) await Tap(Key.B);
            var reference=await Sweep(false);
            var lit=await Sweep(true);
            int worst=0;
            for(int frame=0;frame<lit.Length;frame++)
            {
                int darkened=0;
                for(int i=0;i<lit[frame].Length;i++) if(reference[frame][i]-lit[frame][i]>14) darkened++;
                worst=Math.Max(worst,darkened);
            }
            Check(worst<lit[0].Length*.01,$"{(redrawn?"Redrawn":"Original")} ceiling while turning and at rest: at most {worst}/{lit[0].Length} unexpected shadow samples per frame.");
        }
        if(cellar.RestoredArtwork!=wasRedrawn) await Tap(Key.B);
        window.Mode=mode;
        await Frames(4);

        async Task<byte[][]> Sweep(bool shadows)
        {
            const int turns=7;
            float start=Mathf.DegToRad(174)-turns*FirstPersonWalk.TurnSpeed/60;
            Check(cellar.RestorePose(new(9.4f,8.15f),start,false),"Stand beside the cellar well.");
            lamp.ShadowEnabled=shadows;
            await Frames(3);
            var frames=new byte[turns+3][];
            for(int i=0;i<frames.Length;i++)
            {
                if(i<turns) cellar.Step(Vector2.Zero,1,1d/60);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=view.GetTexture().GetImage();
                if(shadows && i==turns)
                    Check(image.SavePng(Path.Combine(_out,cellar.RestoredArtwork?"ceiling-redrawn.png":"ceiling-original.png"))==Error.Ok,
                        $"Captured the lantern-lit ceiling at {image.GetWidth()}×{image.GetHeight()}.");
                // This patch above the well has a clear line of sight to the lantern.
                int w=image.GetWidth(),h=image.GetHeight();
                var samples=new List<byte>();
                for(int y=h/5;y<h/3;y+=2)
                for(int x=w*2/5;x<w*3/5;x+=4) samples.Add((byte)image.GetPixel(x,y).R8);
                frames[i]=samples.ToArray();
            }
            return frames;
        }
    }
}
