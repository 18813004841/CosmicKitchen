"""Export the V3 design workbook to the runtime JSON (Python 3, no dependencies)."""
import json, sys, zipfile, re
from pathlib import Path
from xml.etree import ElementTree as ET

root = Path(__file__).resolve().parents[1]
book = Path(sys.argv[1]) if len(sys.argv)>1 else next(p for p in root.glob("outputs/*/*v3.xlsx") if not p.name.startswith("~"))
z = zipfile.ZipFile(book)
strings = [''.join(n.itertext()) for n in ET.fromstring(z.read('xl/sharedStrings.xml'))]
sheets = list(ET.fromstring(z.read('xl/workbook.xml')).find('{*}sheets'))
def rows(name):
    i = next(i for i,s in enumerate(sheets,1) if s.get('name')==name)
    for row in ET.fromstring(z.read(f'xl/worksheets/sheet{i}.xml')).findall('.//{*}row'):
        if int(row.get('r'))<5: continue
        d={}
        for c in row:
            v=c.findtext('{*}v')
            if v is not None:
                d[re.sub('[0-9]','',c.get('r'))]=strings[int(v)] if c.get('t')=='s' else v if c.get('t')=='str' else float(v)
        if d.get('A') is not None: yield d

skills={int(r['A']):r for r in rows('技能')}
growth={r['A']:r for r in rows('职业成长')}
enemy={r['A']:r for r in rows('敌人成长')}
items=[dict(id=int(r['A']),flat=r['D'],rate=r['E']) for r in rows('移速道具')]
speed=next(rows('移速道具'))['C']
units=[]
for r in rows('角色'):
    uid=int(r['A'])
    hero=r['Q']=='Hero'
    s=skills[r['G']]
    assert s['B']==uid and s['D']==1 and not r.get('I') and not r.get('K')
    g=growth[r['D']] if hero else enemy[uid]
    u=dict(id=uid,name=r['B'],level=int(r['C']),role=r['D'],element=r['E'],kind=r['Q'],
           model=Path(r['N']).stem,skin=r['O'],job=r['P'],owned=r['F']=='是',
           skillId=int(r['G']),unlock=int(r['H']),skill=s['E'],speed=speed if hero else g['J'],
           speedGain=0 if hero else g['K'])
    for key,col in zip('hp attack armor hpGain attackGain armorGain'.split(),'BCDEFG' if hero else 'DEFGHI'):
        u[key]=g[col]
    # The workbook stores the original V3 values. Apply expedition balance once on export.
    if not hero:
        u['hp']=round(u['hp']*1.4,2)
        u['attack']=round(u['attack']*2.2,2)
    gains=(3.5,3.75,2.5) if hero else (2.5,3.25,1.5)
    for key,factor in zip(('hpGain','attackGain','armorGain'),gains):
        u[key]=round(u[key]*factor,2)
    if hero and (uid==1001 or u['job']=='Warrior'):
        for key in ('hp','hpGain'):
            u[key]=round(u[key]*1.15,3)
    for key,col in zip('power a b c cd duration range width radius velocity effectTime spread'.split(),'IKMWOPQRSTYZ'):
        u[key]=s.get(col,0)
    if u['job']=='Healer':
        # Shield, regeneration and splash healing also scale with base healing.
        u.update(power=.8,cd=6.0)
        if u['element']=='光':
            u.update(a=.45,c=.35)  # Normal bonus and extra rescue below 30% HP.
        elif u['element']=='暗':
            u['b']=.15  # Damage converted to healing per nearby enemy.
    units.append(u)
assert len(set(u['id'] for u in units))==len(units)==47
(root/'Assets/Configs/Resources/Battle.json').write_text(json.dumps(dict(units=units,items=items),ensure_ascii=False,indent=2),encoding='utf8')


