"""Translate the base quest factory in immersive-v1.2.0 to Godot's compact rule table."""
import json
import re
import subprocess
import sys
from pathlib import Path

root=Path(__file__).resolve().parents[2]
repo=root.parent/'Ambermoonnetrepo/Ambermoon.net-immersive-ui'
commit='75447000f2a8eccc08c01a9993d474c8b72645be'
def published(name):
    return subprocess.check_output(['git','-c',f'safe.directory={repo.as_posix()}','-C',str(repo),'show',
                                    f'{commit}:Ambermoon.Core/UI/{name}.cs']).decode('utf-8-sig')
def string(value):
    return json.dumps(value,ensure_ascii=False)
def brace(text,start):
    opening=text[start]
    close={'[':']','{':'}','(':')'}[opening]
    depth=0
    for i in range(start,len(text)):
        if text[i]==opening: depth+=1
        if text[i]==close: depth-=1
        if depth==0: return text[start+1:i],i+1
    raise ValueError(text[start:start+100])
def split(text):
    parts=[]; depth=0; start=0
    for i,c in enumerate(text):
        if c in '([{': depth+=1
        if c in ')]}': depth-=1
        if c==',' and depth==0:
            parts.append(text[start:i].strip()); start=i+1
    if text[start:].strip(): parts.append(text[start:].strip())
    return parts

custom=published('QuestCustomVariables')
variables=dict(re.findall(r'const uint (GlobalVar_\w+) = (\d+)u',custom))
advanced='--advanced' in sys.argv
german='--german' in sys.argv
source=published('Quests').split('List<MainQuest> CreateAdvancedQuests()',1)[1].split('#region Original quests',1)
source=source[0 if advanced else 1]
source=re.sub(r'//[^\n]*','',source)
source=re.sub(r'new OrTrigger<[^>]*>','new OrTrigger',source)
source=re.sub(r'GlobalVar_\w+',lambda m:variables[m[0]],source)
source=' '.join(source.split())
texts=published('QuestTexts')
labels={}
for m in re.finditer(r'GameLanguage.'+('German' if german else 'English')+r', new\(\)\s*\{',texts):
    body,_=brace(texts,m.end()-1)
    labels.update(re.findall(r'(?:Main|Sub)QuestType\.(\w+),\s*"([^"]+)"',body))
visits=set(); speakers=set()
wind='115, 116, 117, 118, 120, 121, 122, 123, 124, 125, 126'

def pred(source):
    s=source.replace('(g, e) => ','').replace('g.CurrentSavegame!.','g.CurrentSavegame.')
    replacements={'IsGlobalVariableSet(g, e, ':'j.Flag(', 'g.CurrentSavegame.GetGlobalVariable(':'j.Flag(',
        'IsEventBitSet(g, e, ':'j.EventBit(', 'IsKeywordLearned(g, e, ':'j.Word(', 'g.GetTotalItemCount(':'j.Item(',
        'AntidoteMade(g, e)':'j.Antidote', 'MadmanKilled(g, e)':'j.MadmanKilled',
        'g.CurrentSavegame.IsDoorLocked(10) == false':'j.Door(10)',
        'WindgateRepaired(g, e)':'j.WindgateRepaired','g.CurrentSavegame.IsSpecialItemActive(SpecialItemPurpose.WindChain)':'j.Special(134)',
        'g.CurrentSavegame.GetEventBit(433, 2)':'j.EventBit(433,3)', 'g.CurrentSavegame.GetCharacterBit(433, 0)':'j.Hidden(433,1)',
        'AntidoteMade':'j.Antidote','MadmanKilled':'j.MadmanKilled'}
    for a,b in replacements.items(): s=s.replace(a,b)
    s=s.replace('j.j.MadmanKilled','j.MadmanKilled')
    s=s.replace('g.PartyMembers.Any(p => p.Index == 16)','j.InParty(16)')
    s=s.replace('Enumerable.Range(1, 4).All(index => g.CurrentSavegame.GetCharacterBit(409, (uint)index))',
                'Enumerable.Range(2, 4).All(slot => j.Hidden(409,slot))')
    s=re.sub(r'g\.CurrentSavegame\.Get(Event|Character)Bit\((\d+), (\d+)\)',
             lambda m: f"j.{'EventBit' if m[1]=='Event' else 'Hidden'}({m[2]},{int(m[3])+1})",s)
    s=re.sub(r'!g\.CurrentSavegame\.IsChestLocked\((\d+)\)',lambda m:f'j.Chest({int(m[1])+1})',s)
    if re.search(r'\bg\b|\be\b',s): raise ValueError(s)
    return s

def rule(call,inherited=None):
    call=re.sub(r'^\(g, t\) => ','',call)
    name=call[:call.index('(')].removeprefix('new ')
    args=split(brace(call,call.index('('))[0])
    if name in ('NextSubQuestActivatedTrigger','PreviousSubQuestCompletedTrigger'):
        return [('Next' if name.startswith('Next') else 'Previous','',False)]
    phase=next((x.split('.')[-1] for x in args if x.startswith('TriggerType.')),inherited)
    args=[x for x in args if x not in ('game','g','this','t') and not x.startswith('TriggerType.')]
    if name=='OrTrigger': return [term for nested in args for term in rule(nested,phase)]
    a=', '.join(args); counter=False
    if name=='GlobalVariableTrigger': test=('!' if len(args)>1 and args[1]=='false' else '')+'j.Flag('+args[0]+')'
    elif name=='PredicateTrigger': test=pred(args[0])
    elif name=='KeywordLearnedTrigger':
        word,flag,owner=args[:3]
        speakers.update((int(word),'PartyMember' if 'PartyMember' in owner else 'NPC',int(id),int(flag)) for id in re.findall(r'\d+',owner))
        test='j.Flag('+flag+')'
    elif name=='CharacterVisibilityTrigger': test=('!' if args[2]=='true' else '')+f'j.Hidden({args[0]},{args[1]})'
    elif name in ['ChestUnlockedTrigger','DoorUnlockedTrigger','EventDisabledTrigger','TileChangeTrigger']:
        method={'ChestUnlockedTrigger':'Chest','DoorUnlockedTrigger':'Door','EventDisabledTrigger':'EventBit','TileChangeTrigger':'Tile'}[name]
        test=f'j.{method}({a})'
    elif name=='ExplorationTrigger':
        visits.add(tuple(map(int,args))); test=f'j.Visited({a})'
    elif name=='ReachedTheMetalDoor':
        visits.update([(354,16,18),(354,15,18)])
        test='(j.Visited(354,16,18) || j.Visited(354,15,18))'
    elif name=='EnteredDorinasCave':
        visits.add((346,14,4)); test='(j.Entered(346) || j.Flag(61) || j.Flag(45))'
    elif name=='ItemObtainedTrigger':
        counter=True; test=' + '.join('j.Item('+i+')' for i in args)
    elif name=='ChestsUnlockedTrigger':
        counter=True; test=' + '.join('(j.Chest('+i+') ? 1 : 0)' for i in args)
    elif name=='CountTrigger':
        counter=True
        flags=args[0].replace('WindgateVariables',wind)
        parts=['(j.Flag('+n+') ? 1 : 0)' for n in re.findall(r'\d+',flags)]
        if len(args)>1: parts+=['j.Item('+n+')' for n in re.findall(r'\d+',args[1])]
        test=' + '.join(parts)
        if 'paired: true' in args:
            ids=zip(re.findall(r'\d+',flags),re.findall(r'\d+',args[1]),strict=True)
            test=' + '.join(f'(j.Flag({f}) || j.Item({i}) > 0 ? 1 : 0)' for f,i in ids)
        elif len(args)>2:
            test=f'({test}) >= {int(args[2])}'
            counter=False
    else: raise ValueError(name)
    return [(phase,test,counter)]

def actions(text):
    if not text: return []
    ids=re.findall(r'SubQuestType\.(\w+)',text)
    if 'var moragQuest' in text: return ['Activate:'+ids[0]]
    if 'foreach (var amuletQuest' in text: return ['HideAmuletSteps']
    if 'SetGlobalVariable(' in text: return ['Set:'+re.search(r'SetGlobalVariable\((\d+)',text)[1]]
    if text.startswith('subQuest =>'): return ['Requires:'+ids[0],'Complete:'+ids[1]]
    op={'HideOtherOpenQuests':'Hide','AddAsRequiredTo':'Requires','CompleteOtherQuests':'Complete','CompleteOtherActiveQuests':'CompleteActive'}[text.split('(')[0].strip()]
    return [op+':'+x for x in ids]

def arr(items): return '['+', '.join(map(string,items))+']'
npcs={x['id']:x['name'] for x in json.loads((root/'game/art/interface/npcs.json').read_text())}
party={x['id']:x['name'] for x in json.loads((root/'game/art/party/companions.json').read_text())}
lab=root.parent/'Ambermoon-Remaster-Lab/amberdata'
if advanced:
    lab=root.parent/'.tools/ambermoon-advanced-content/lab'
    npcs={x['id']:x['name'] for x in json.loads((lab/'gamedata/npcs.json').read_bytes()) if x}
items=json.loads((lab/'gamedata/items.json').read_text())
item_names={x['id']:x['name'] for x in items if x}
if german:
    localized=root/'game/art/advanced/german'
    npcs={x['id']:x['name'] for x in json.loads((localized/'interface/npcs.json').read_bytes())}
    party={x['id']:x['name'] for x in json.loads((localized/'party/companions.json').read_bytes())}
    item_names={x['id']:x['name'] for x in json.loads((localized/'inventory/catalog.json').read_bytes())['items']}
    map_names=json.loads((localized/'world/map-texts.json').read_bytes())

def source_name(k,i):
    if k=='Custom':return 'Shandra'
    if k in ('NPC','PartyMember','Item'):
        return {'NPC':npcs,'PartyMember':party,'Item':item_names}[k][int(i)].title().replace("'S ","'s ")
    nums=list(map(int,re.findall(r'\d+',i)))
    m=json.loads((lab/f'maps/map_{nums[0]:03}.json').read_text())
    if k=='TextPopupNPC':
        actor=next(c for c in m['characters'] if c['slot']==nums[1]+1)
        x,y=actor['x'],actor['y']
    else: _,x,y=nums
    map_name=map_names[str(nums[0])]['Name'] or m['name'] if german else m['name']
    if german:
        return f"{map_name} ({x}, {y})"
    return f"{map_name.title()} ({x}, {y})"

classname='AdvancedCampaignQuestData' if advanced else 'CampaignQuestData'
lines=['// Generated from the published English quest factory by tools/story/import_journal.py.',
       *(['using System.Linq;'] if advanced else []),
       'internal static class '+classname,'{','    internal static readonly CampaignStage[] Stages =','    [']
keys=set(); mains=set()
localized_stages={}
for m in re.finditer(r'new SubQuest\(this, mainQuest(?:, (QuestState.\w+))?\) \{',source):
    body,_=brace(source,m.end()-1)
    fields=dict(re.split(r'\s*=\s*',f,maxsplit=1) for f in split(body))
    key=fields['Type'].split('.')[-1]; main=key.split('_',1)[0]
    keys.add(key); mains.add(main)
    minimum=int(fields.get('MinAmount','1').replace('(uint)WindgateVariables.Length','11'))
    triggers=fields['Triggers'].strip()[1:-1]
    rules=[r for t in split(triggers) for r in rule(t)]
    restrictions=re.findall(r'SubQuestType\.(\w+)',fields.get('RequiredCompletedQuests',''))
    where=source_name(fields['SourceType'].split('.')[-1],fields['SourceIndex'])
    if german:
        localized_stages[key]=dict(GroupTitle=labels[main],Title=labels[key],Source=where)
        continue
    args=[string(main),string(labels[main]),string(key),string(labels[key]),string(where),
          str(minimum),fields.get('Final','false'),str(bool(m[1])).lower(),
          str(any(r[0]=='Previous' for r in rules)).lower(),str(any(r[0]=='Next' for r in rules)).lower(),arr(restrictions),
          arr(actions(fields.get('PostActivationAction'))),arr(actions(fields.get('PostCompletionAction')))]
    lines.append('        new('+', '.join(args)+',')
    lines.append('            [')
    for phase,test,counter in rules:
        if phase in ('Previous','Next'):continue
        val=test if counter else f'{test} ? 1 : 0'
        lines.append('                new('+str(phase=='Activation').lower()+', '+str(counter).lower()+', j => '+val+'),')
    lines.append('            ]),')
lines+=['    ];','    internal static readonly (int Word,string Partner,int Id,int Flag)[] KeywordSources =',
        '        ['+', '.join(f'({w},{string(t)},{i},{f})' for w,t,i,f in sorted(speakers))+'];',
        '    internal static readonly (int Map,int X,int Y)[] Places =',
        '        ['+', '.join(f'({m},{x},{y})' for m,x,y in sorted(visits))+'];','}']
assert (len(keys),len(mains))==((97,23) if advanced else (112,28)),(len(keys),len(mains))
if german:
    Path(sys.argv[sys.argv.index('--german')+1]).write_text(json.dumps(localized_stages,ensure_ascii=False),encoding='utf-8')
else:
    (root/f'game/{classname}.cs').write_text('\n'.join(lines)+'\n',encoding='utf-8')
print(f'{len(mains)} quest groups and {len(keys)} stages from {commit}')
