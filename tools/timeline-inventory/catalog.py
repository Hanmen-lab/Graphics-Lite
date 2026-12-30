"""Expand source declarations into an auditable Timeline planning catalogue.

Run Inventory.csproj first, then this script from the repository root.
No game process is accessed; defaults/conditions remain source expressions, not live values.
"""
import collections
import itertools
import json
import pathlib
import re

ROOT = pathlib.Path(__file__).resolve().parents[2]
DOCS = ROOT / 'docs'
classes = json.loads((DOCS / 'timeline-source-sites.json').read_text(encoding='utf-8'))
schemas = {
    'FloatParam': 'key value min max format label tooltip softMax',
    'BoolParam': 'key value label tooltip', 'ColorParam': 'key value label tooltip',
    'VectorParam': 'key value size label tooltip', 'CurveParam': 'key label identity hueAxis tooltip',
    'MaskParam': 'key value label tooltip', 'TextParam': 'key label tooltip',
    'ChoiceParam': 'key value options names label tooltip', 'ListParam': 'key value names label tooltip',
    'NameParam': 'key names label tooltip', 'FileParam': 'key folder pattern label tooltip recursive previews previewAspect',
}

def subst(expr, env):
    # Substitute identifiers only outside quoted strings.
    return re.sub(r'"(?:\\.|[^"\\])*"|\b[A-Za-z_]\w*\b',
                  lambda m: str(env.get(m[0], m[0])) if not m[0].startswith('"') else m[0], expr)

def string(expr):
    if expr is None or expr == 'null': return None
    expr = re.sub(r'\((\d+)\s*\+\s*(\d+)\)', lambda m: str(int(m[1])+int(m[2])), expr)
    parts = re.split(r'\s*\+\s*(?=(?:[^"\\]*(?:\\.[^"\\]*)*"[^"\\]*(?:\\.[^"\\]*)*")*[^"\\]*$)', expr)
    result = []
    for part in parts:
        part = part.strip()
        if re.fullmatch(r'"(?:\\.|[^"\\])*"', part): result.append(json.loads(part))
        elif part.isdigit(): result.append(part)
        else: return None
    return ''.join(result)

def environments(c, site):
    loops = site['loops']
    if not loops: return [{}]
    if c['name'] == 'Bloom': return [{'i': i} for i in range(6)]
    if c['name'] == 'SunFlares':
        ray = loops == ['g < 2']
        return [{'g': i, 'n': json.dumps(('Ray' if ray else 'Ghost')+str(i+1)),
                 'l': json.dumps(('Rays ' if ray else 'Ghost ')+str(i+1))} for i in range(2 if ray else 4)]
    if c['name'] == 'Sky': return [{'i': i, 'n[i]': json.dumps(str(i+1))} for i in range(4)]
    if c['name'] == 'ColorGrading':
        if len(loops) == 2:
            names = ['Red', 'Green', 'Blue']
            return [{'o': o, 'i': i, 'names[o]': json.dumps(names[o]), 'names[i]': json.dumps(names[i])}
                    for o,i in itertools.product(range(3), repeat=2)]
        keys = ['MasterCurve','RedCurve','GreenCurve','BlueCurve','HueVsHueCurve','HueVsSatCurve','SatVsSatCurve','LumVsSatCurve']
        labels = ['Master','Red','Green','Blue','Hue vs Hue','Hue vs Sat','Sat vs Sat','Lum vs Sat']
        return [{'i': i, 'curveKeys[i]': json.dumps(k), 'curveLabels[i]': json.dumps(labels[i])} for i,k in enumerate(keys)]
    raise ValueError(('Unreviewed constructor loop',c['name'],loops))

def expand(expr, env):
    for key in sorted((k for k in env if '[' in k), key=len, reverse=True): expr=expr.replace(key, str(env[key]))
    return subst(expr, env)

rows=[]
for c in classes:
    for light_type in (['Directional','Point','Spot'] if c['name']=='Lights' else [None]):
        module = light_type+'Lights' if light_type else string(c['props']['Id'])
        title = light_type+' Lights' if light_type else string(c['props']['Name'])
        assert module and title, c['name']
        for site in c['sites']:
            for env in environments(c, site):
                typ=site['type'].split('<')[0]
                names=schemas[typ].split()
                args={a['name'] or names[i]:expand(a['value'],env) for i,a in enumerate(site['arguments'])}
                key=string(args['key']); assert key, (c['name'],args['key'])
                if light_type:
                    if key=='Sun' and light_type!='Directional': continue
                    if key in ['FollowCamera','Pitch','Yaw'] and light_type=='Point': continue
                    if key=='Range' and light_type=='Directional': continue
                    if key=='SpotAngle' and light_type!='Spot': continue
                    if typ=='FileParam' and light_type=='Directional': continue
                statement=site['statement'] or ''
                per_object='.Each()' in statement or (c['name']=='VolumetricVolumes' and 'Bind(' in statement) or (c['name']=='VolumetricVolumes' and site['helper'])
                mirror='AddMirror(' in statement
                mode={'FloatParam':'linear', 'ColorParam':'color', 'VectorParam':'vector', 'BoolParam':'step',
                      'ChoiceParam':'step', 'ListParam':'step', 'MaskParam':'step', 'FileParam':'asset-step',
                      'NameParam':'reference-step', 'TextParam':'custom-text', 'CurveParam':'curve-adapter'}[typ]
                decision='candidate'
                notes=[]
                if c['props'].get('InConfig')=='true': decision='exclude'; notes.append('Install/capture preference; not a scene animation value.')
                if mirror: decision='alias'; notes.append('Use Ambient.Intensity as canonical target; do not create a duplicate track.')
                if module=='ColorGrading' and key=='MixerChannel': decision='exclude';notes.append('UI selector only; expose all nine Mixer<Output><Input> values instead.')
                if key=='Name' and light_type: decision='exclude'; notes.append('Object rename, not an animated visual property.')
                if typ=='TextParam' and decision=='candidate': decision='adapter';notes.append('Stored object/path list: stable references and import remapping required.')
                if typ in ['CurveParam','FileParam','NameParam'] and decision=='candidate': decision='adapter'
                if typ=='ListParam' and decision=='candidate':
                    decision='adapter'; mode='asset-step'
                    notes.append('Named LUT/look/spectral asset selection: step stable names, preload/cache resources, never animate list indexes.')
                if per_object: notes.append('Bind a stable object key at track creation; never follow the currently selected object.')
                if c['name'].startswith('Aura'): notes.append('Requires optional Aura2_Core plugin.')
                if c['name']=='DeferredDecals': notes.append('HS2 only; not instantiated in AI build.')
                if typ=='FloatParam' and string(args.get('format','"0.00"'))=='0': notes.append('UI rounds to integer; inspect destination type before choosing continuous or integer-step interpolation.')
                if re.search(r'Resolution|Downsampl|Downscal|Iterations|Samples|Quality|Engine|RenderingPath|Msaa|RaymarchPreset',key): notes.append('Review resource/history rebuild cost; discrete resource settings must change only at key boundaries.')
                if re.search(r'Debug|Visuali[sz]|Preview|Show|Outline',key): notes.append('Diagnostic candidate; keep in an optional group, not silently omitted.')
                if module=='Sky': notes.append('Applicable shader kind/texture property must exist; keep target registered while hidden.')
                if typ=='ColorParam': notes.append('RGB float track; Param forces alpha=1. Do not round-trip through preset hex strings.')
                if typ=='CurveParam': notes.append('V1: step entire curve; smooth morph requires a defined resampling/topology policy.')
                if typ=='FileParam': notes.append('Preload assets; step by stable path; no disk/asset bundle load per playback frame.')
                if typ=='NameParam': notes.append('Resolve name to stable object identity; names alone are not unique.')
                if module=='DepthOfField' and key=='FocusDistance': notes.append('Effective in Manual focus; Target/Auto drive focus themselves.')
                if light_type and key in ['Pitch','Yaw']: notes.append('Rotation adapter and explicit wrap/turn policy; avoid shortest-path assumption for full revolutions.')
                row={'id':module+'.'+key,'module':module,'moduleName':title,'class':c['name'],
                     'tab':c['props'].get('Tab'),'key':key,'label':string(args.get('label')) or key,
                     'type':site['type'],'scope':'object' if per_object else 'scene','decision':decision,
                     'interpolation':mode,'advanced':'.Adv()' in statement,'conditional':'.When(' in statement or bool(site['conditions']) or c['name']=='Sky',
                     'source':c['file'],'line':site['line'],'arguments':args,'conditions':site['conditions'],
                     'declaration':statement,'notes':notes}
                rows.append(row)
        if c['objectModule']:
            rows.append({'id':module+'.On','module':module,'moduleName':title,'class':c['name'],'tab':c['props'].get('Tab'),
                         'key':'On','label':'Object enabled','type':'ObjectModule.GetOn/SetOn','scope':'object','decision':'candidate',
                         'interpolation':'step','advanced':False,'conditional':False,'source':'src/HS2PostProcessing/Core/ObjectModule.cs',
                         'line':165,'arguments':{},'conditions':[],'declaration':'Object On state is serialized separately from Params.',
                         'notes':['Synthetic catalogue entry: object on/off is outside Module.AllParams; implement an object adapter.']})

ids=[r['id'] for r in rows]
assert len(ids)==len(set(ids)), [x for x,n in collections.Counter(ids).items() if n>1]
counts=collections.Counter(r['decision'] for r in rows)
payload={'scope':'All constructor-declared stable module Params, helper factories and finite loops, plus object On. Source audit, not runtime validation.',
         'moduleClasses':len(classes),'moduleInstances':len(set(r['module'] for r in rows)),
         'declarationSites':sum(len(c['sites']) for c in classes),'counts':dict(counts),'rows':rows}
(DOCS/'timeline-parameter-catalog.json').write_text(json.dumps(payload,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')

def esc(x): return str(x).replace('|','\\|').replace('\n',' ').replace('\r','')
detail=['# Timeline — danh mục tham số stable','',
        'Sinh từ mã nguồn bằng `tools/timeline-inventory`. Giá trị mặc định/phạm vi là biểu thức nguồn, không phải giá trị đang chạy trong Studio.',
        'Không lọc theo tab đang mở, trạng thái bật/tắt, Advanced hoặc điều kiện hiển thị. Mỗi dòng là một loại đích; đích object có thể có nhiều track theo từng object.',
        '',f'Tổng: **{len(rows)}** dòng / **{payload["moduleInstances"]}** module instances; {dict(counts)}.',
        '', 'Quy ước: `candidate` = dự kiến hỗ trợ, chưa kiểm chứng runtime; `adapter` = cần xử lý riêng; `alias` = dùng đích gốc; `exclude` = không đưa vào animation.',
        'Xem JSON để có đầy đủ options, biểu thức điều kiện, khai báo, ghi chú và nguồn. `linear` không có nghĩa mọi slider phải nội suy tuyến tính: Timeline curve cung cấp factor; adapter cần clamp/ràng buộc giá trị.', '']
for module in sorted(set(r['module'] for r in rows)):
    group=[r for r in rows if r['module']==module]
    detail += [f'## {group[0]["moduleName"]} (`{module}`) — {len(group)}','',
               '| Key / nhãn | Kiểu | Phạm vi | Dự kiến | Mặc định; min…max | UI | Nguồn |',
               '|---|---|---|---|---|---|---|']
    for r in group:
        a=r['arguments'];default=a.get('value','—');rng=f'; {a["min"]} … {a["max"]}' if 'min' in a else ''
        flags=', '.join(x for x,b in [('Advanced',r['advanced']),('Conditional',r['conditional'])] if b) or 'Normal'
        source=f'[{pathlib.Path(r["source"]).name}:{r["line"]}](../{r["source"]}#L{r["line"]})'
        detail.append('| '+' | '.join(esc(v) for v in [f'`{r["key"]}` / {r["label"]}',r['type'],r['scope'],r['decision']+' / '+r['interpolation'],default+rng,flags,source])+' |')
    detail.append('')
(DOCS/'TIMELINE_PARAMETER_CATALOG.md').write_text('\n'.join(detail),encoding='utf-8')
print(json.dumps({k:v for k,v in payload.items() if k!='rows'},ensure_ascii=False))
print('Types:',dict(collections.Counter(r['type'].split('<')[0] for r in rows)))
print('Object:',sum(r['scope']=='object' for r in rows),'Advanced:',sum(r['advanced'] for r in rows),'Conditional:',sum(r['conditional'] for r in rows))
