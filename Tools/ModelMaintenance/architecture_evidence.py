"""Read-only evidence/checkpoint collector for Phase 01B/C. Never alters source assets."""
from pathlib import Path
import hashlib,json,subprocess,sys
ROOT=Path(r'E:/Unity_/Paw Arena');OUT=ROOT/'Docs/Character/ActiveRagdoll/Evidence'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def dump(n,d):OUT.mkdir(parents=True,exist_ok=True);(OUT/n).write_text(json.dumps(d,indent=2,ensure_ascii=False),encoding='utf-8')
paths=[]
for folder in ['Assets/_Project/Prefabs','Assets/_Project/Scenes','Assets/_Project/Models/Characters','Assets/_Project/Materials/Characters','Assets/_Project/ScriptableObjects','Assets/_Project/Scripts/Gameplay','ProjectSettings','Packages']:
    paths.extend(p for p in (ROOT/folder).rglob('*') if p.is_file())
paths.extend(ROOT/'Blender/Characters'/n for n in ['Character_Deformation_R06_Final.blend','Character_Animation_ControlRig.blend','Character_Animation_Idle_Baked.blend'])
state={p.relative_to(ROOT).as_posix():sha(p) for p in paths}
if '--verify' in sys.argv:
    before=json.loads((OUT/'Protected_Asset_Hashes.json').read_text(encoding='utf-8'))
    changes=[p for p,h in before.items() if state.get(p)!=h]
    dump('Protection_Verification.json',dict(passed=not changes,changed=changes,count=len(before)))
    print('Protected assets:',len(before),'changed:',changes)
else:
    if (OUT/'Protected_Asset_Hashes.json').exists():raise RuntimeError('Checkpoint exists; refusing overwrite')
    dump('Protected_Asset_Hashes.json',state)
    dump('Initial_Git_State.json',dict(status=subprocess.check_output(['git','status','--short'],cwd=ROOT,text=True),branch=subprocess.check_output(['git','branch','--show-current'],cwd=ROOT,text=True).strip()))
    settings={p.relative_to(ROOT).as_posix():p.read_text(encoding='utf-8-sig') for p in [ROOT/'ProjectSettings/ProjectVersion.txt',ROOT/'ProjectSettings/TimeManager.asset',ROOT/'ProjectSettings/DynamicsManager.asset',ROOT/'ProjectSettings/TagManager.asset',ROOT/'ProjectSettings/InputManager.asset',ROOT/'ProjectSettings/ProjectSettings.asset',ROOT/'Packages/manifest.json',ROOT/'Packages/packages-lock.json']}
    settings.update({p.relative_to(ROOT).as_posix():p.read_text(encoding='utf-8-sig') for p in (ROOT/'Assets/_Project').rglob('*.asmdef')})
    dump('Project_Settings_Snapshot.json',settings)
    print('Protected',len(state),'files; settings captured; no production changes.')
