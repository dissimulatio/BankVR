"""Run with Python 3.9+ in the extracted release. Standard library only."""
from pathlib import Path
from decimal import Decimal, ROUND_HALF_UP
from fractions import Fraction as Q
import json
project=Path(__file__).resolve().parents[2]
r=project/'Assets'/'StreamingAssets'/'BankVR'
materials=project/'CourseMaterials'
def exists(rel):return (r/rel).is_file() or (materials/rel).is_file()
def load(n):return json.loads((r/'Data'/(n+'.json')).read_text(encoding='utf8'))
m=load('manifest');doc=load('documents');st=load('stages');forms=load('forms');answers=load('answers');score=load('scoring');cr=load('critical_errors');laws=load('legislation')['records'];events=load('timeline')
assert all((r/p).is_file() for p in m['files'].values())
assert len({e['id'] for e in events})==len(events)
assert len(laws)==len({l['id'] for l in laws})
assert all(exists(l['local']) and l['quote'] and l['ref'] for l in laws)
ids={l['id'] for l in laws};assert all(set(s['laws'])<=ids for s in st['stages'])
for scope,parts in st['routes'].items():
 seen=[];p=parts[0]
 while p in st['parts']:
  assert p not in seen
  seen.append(p);part=st['parts'][p]
  assert part['scope']==scope and all(i in doc for i in part['available'])
  assert all(doc[k]['receivedOrCreated']<=part['timeISO'] for k in part['available'])
  if scope=='main':assert all(doc[k]['scope']=='main' for k in part['available'])
  p=part['next']
 assert seen==parts and p==scope+'.report'
for id,dr in doc.items():
 assert all(exists(file) for file in dr['assets'].values())
 assert any(id in e['produces'] and e['id']==dr['event'] for e in events)
 assert dr['visibleAfter'].split('.')[0] in set(st['parts'])|set(st['routes'])
fs={f['id']:f for form in forms.values() for f in form['fields']}
assert set(fs)==set(answers)==set(score['fieldWeightsRational'])==set(load('hints')['fields'])
assert len(fs)==sum(len(f['fields']) for f in forms.values())
def frac(k,val):
 a=answers[k];ex=a['expected'];rule=a['rule']
 if rule=='number':
  try:return Q(Decimal(str(val).replace(' ','').replace(',','.'))==Decimal(str(ex)))
  except Exception:return Q(0)
 if not isinstance(val,list) or len(set(val))<len(val) or not set(val)<=set(fs[k]['options']):return Q(0)
 if rule=='single':return Q(val==ex)
 if rule=='multiple':return Q(max(0,len(set(ex)&set(val))-len(set(val)-set(ex))),len(ex))
 return Q(sum(i<len(val) and v==val[i] for i,v in enumerate(ex)),len(ex))
def total(d):return sum(Q(*w)*frac(k,d.get(k)) for k,w in score['fieldWeightsRational'].items())
for k,a in answers.items():
 assert a['rule']==fs[k]['widget'] and fs[k]['initial'] is None
 if a['rule']!='number':assert set(a['expected'])<=set(fs[k]['options'])
correct={k:a['expected'] for k,a in answers.items()}
for c in cr:assert set(c['options'])<=set(fs[c['field']]['options']) and c['remedy'] in ids
allwrong={k:('-100' if a['rule']=='number' else list(reversed(a['expected']))[1:1] if a['rule']=='order' else [v for v in fs[k]['options'] if v not in a['expected']][:1]) for k,a in answers.items()}
assert total(correct)==100 and total(allwrong)==0 and total({})==0
assert total({'S04a-1':['1','2','4']})==Q(21,4)
assert total({'S04a-1':list(fs['S04a-1']['options'])})==Q(7,2)
assert frac('S02a-4','76,92')==1 and frac('S02a-5','113 333,33')==1
assert total({**correct,'S11a-1':['1']})==96
assert total({k:v for k,v in correct.items() if k.startswith('S')})==100
assert sum(score['primaryWeights'].values())==100
for s in st['stages']:
 fields=[k for p in s['parts'] for k in st['parts'][p]['fields']]
 assert sum(Q(*score['fieldWeightsRational'][k]) for k in fields)==s['weight']
data=load('case_data');tx=data['transactions']
assert [x['balanceAfter'] for x in tx]==[2600000,5200000,3050000,1200000]
assert sum(x['amount'] for x in tx[:2])==5200000 and sum(x['amount'] for x in tx[2:])==4000000
assert round(400/5.2,2)==76.92 and round(5200000/(sum(data['priorInflowRub'])/3),1)==45.9
assert data['newOrder']['posted'] is False and data['parties']['Т-01']['knownAfter']=='E12'
assert 'D17' not in st['parts']['V01a']['available'] and 'D19' not in st['parts']['V02a']['available']
assert 'D13' not in st['parts']['S04a']['available'] and 'D27' not in st['parts']['S06b']['available']
for form in forms.values():
 for f in form['fields']:assert set(f['sourceDocuments'])<=set(st['parts'][form['partId']]['available'])
assert set(st['routes']['main'])=={x for x in st['parts'] if x.startswith('S')}
print(json.dumps({'case':m['caseId'],'documents':len(doc),'fields':len(fs),'routes':len(st['routes']),'mainStages':12,'maxScore':100,'wrongScore':0,'partialS04':5.25,'allSelectedS04':3.5,'badS11':96,'headsetTested':False,'unityAppTested':False,'ok':True},ensure_ascii=False,indent=2))
