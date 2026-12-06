"""Build the Phase01B/C evidence package, not a production character implementation.

Inputs are read-only. All generated outputs are confined to Docs/Character/ActiveRagdoll.
Author-written engineering contracts beside the output are retained, never synthesized away.
"""
from pathlib import Path
import hashlib, json, re, math, html, zipfile, shutil
import numpy as np

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Docs/Character/ActiveRagdoll'
E=OUT/'Evidence'; D=OUT/'Diagrams'; A=OUT/'ADRs'
PRIOR=ROOT/'Blender/Characters/Unity_Integration_Review'
for folder in (E,D,A): folder.mkdir(parents=True,exist_ok=True)
def digest(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def read(p): return p.read_text(encoding='utf-8-sig')
def write(name,text): (OUT/name).write_text(text.strip()+'\n',encoding='utf-8')
def dump(name,data,classification='PROVISIONAL'):
    payload={'schema_version':1,'classification':classification,
             'classification_rule':'Inherited by fields unless locally overridden. Design is not runtime proof.',
             'data':data}
    (OUT/(name+'.json')).write_text(json.dumps(payload,indent=2,ensure_ascii=False,allow_nan=False)+'\n',encoding='utf-8')
def vec(x): return np.array(x,dtype=float)
def norm(x): return x/np.linalg.norm(x)

# Preserve exact prior evidence and identify its provenance. No mesh audit or Blender edits.
evidence_names=['Character_Physics_Anatomy.json','Character_Corrective_BlendShape_Map.json',
 'Character_Bone_Axis_Mapping.json','Character_Coordinate_Contract.json','Character_Scale_Profile.json',
 'Character_Import_Validation.json','Unity_Inspector_Data.json','Character_Dependency_Map.json',
 'Character_Integration_Acceptance.json','Character_Export_Lock.json']
provenance=[]
for name in evidence_names:
    source=PRIOR/name; shutil.copy2(source,E/name)
    provenance.append({'path':source.relative_to(ROOT).as_posix(),'sha256':digest(source),
                       'classification':'MEASURED','scope':'Prior import evidence, preserved verbatim; not a new runtime test'})
dump('Evidence/Provenance',provenance,'MEASURED')
settings_text=read(ROOT/'ProjectSettings/DynamicsManager.asset')
matrix_hex=re.search(r'm_LayerCollisionMatrix: (\w+)',settings_text).group(1)
matrix_bytes=bytes.fromhex(matrix_hex)
layer_names={0:'Default',5:'UI',8:'Ground',9:'Player',10:'Bot',11:'Hitbox',12:'GameplayTrigger',13:'ActiveRagdoll'}
serialized_pairs=[]
for layer_a,name_a in layer_names.items():
    mask=int.from_bytes(matrix_bytes[layer_a*4:layer_a*4+4],'little')
    for layer_b,name_b in layer_names.items():
        if layer_a<=layer_b:serialized_pairs.append({'a':layer_a,'b':layer_b,'names':[name_a,name_b],'collides':bool(mask&(1<<layer_b))})
dump('Evidence/Serialized_Collision_Layers',{'method':'32 little-endian uint32 masks decoded from serialized PhysicsManager matrix; not a runtime call after legacy mutation',
 'source':'ProjectSettings/DynamicsManager.asset:20','pairs':serialized_pairs,'runtime_override':'CatActiveRagdoll.ConfigureCollisionLayer changes layer13 at initialization'},'DERIVED')
anatomy=json.loads(read(PRIOR/evidence_names[0])); bones={b['name']:b for b in anatomy['bones']}
hierarchy=json.loads(read(PRIOR/'Unity_Inspector_Data.json'))['hierarchy']
parents={b['name']:b['parent'] for b in hierarchy}
arm_span=sum(bones['Left'+n]['length_metres'] for n in ('UpperArm','LowerArm','Hand'))
leg_share=bones['LeftUpperLeg']['length_metres']/(bones['LeftUpperLeg']['length_metres']+bones['LeftLowerLeg']['length_metres'])
dump('R06_Physics_Anatomy',{'source':provenance[0], 'bones':anatomy['bones'],
 'derived':{'upper_leg_share':leg_share,'shoulder_span_m':float(np.linalg.norm(vec(bones['LeftUpperArm']['head_metres'])-vec(bones['RightUpperArm']['head_metres']))),
 'hip_span_m':float(np.linalg.norm(vec(bones['LeftUpperLeg']['head_metres'])-vec(bones['RightUpperLeg']['head_metres']))),'arm_chain_span_m':arm_span},
 'caveats':['Weighted regions are not sealed anatomical volumes.','No measured final collider fit, density or physics mass.','Knee support-loop suitability not re-audited; rest pivots remain locked.']},'DERIVED')

body_specs=[('Pelvis',None,'Hips',.24),('UpperTorso','Pelvis','Spine',.24),('Head','UpperTorso','Head',.12)]
for side in ('Left','Right'):
    for segment,parent,ratio in [('UpperArm','UpperTorso',.05),('LowerArm',side+'UpperArm',.03),('Hand',side+'LowerArm',.02),
                                 ('UpperLeg','Pelvis',.06),('LowerLeg',side+'UpperLeg',.02),('Foot',side+'LowerLeg',.02)]:
        body_specs.append((side+segment,parent,side+segment,ratio))
body_ids=[s[0] for s in body_specs]
body_rows=[]; frames=[]
for name,parent,bone,ratio in body_specs:
    b=bones[bone]; start=vec(b['head_metres']); end=vec(b['tail_metres'])
    region=b.get('weighted_region_bounds')
    if name=='UpperTorso':
        end=vec(bones['Head']['head_metres'])
        regions=[bones[n]['weighted_region_bounds'] for n in ('Spine','Chest')]
        lo=np.min([r['min'] for r in regions],axis=0); hi=np.max([r['max'] for r in regions],axis=0)
        region={'min':lo.tolist(),'max':hi.tolist(),'center':((lo+hi)/2).tolist(),'size':(hi-lo).tolist()}
    primitive='Sphere' if name.endswith('Hand') or name=='Head' else 'Box' if name.endswith(('Foot','LowerLeg')) else 'Capsule'
    radius=b['collider_candidate'].get('weighted_surface_radius_p90_metres')
    seed={'primitive':primitive,'center_local_m':(vec(region['center'])-start).tolist() if region else [0,0,0],
          'axis_direction_local':norm(end-start).tolist(),'region_box_size_m':region['size'] if region else None,
          'radius_p90_m':radius,'capsule_height_seed_m':max(float(np.linalg.norm(end-start)),2*radius) if primitive=='Capsule' and radius is not None else None,
          'sphere_radius_seed_m':max(region['size'])/2 if primitive=='Sphere' and region else None,
          'fit_status':'PROVISIONAL_SEED_REQUIRES_SILHOUETTE_AND_COLLISION_TEST','approved_dimensions':None}
    body_rows.append({'id':name,'parent':parent,'origin_world_bind_m':start.tolist(),'rotation_world_bind_xyzw':[0,0,0,1],
                     'visual_seed':bone,'mass_share':ratio,'prototype_mass_kg':12*ratio,'collider_seed':seed,
                     'constraints':'None on Rigidbody; structural joint translations locked','mass_scale':1,'connected_mass_scale':1})
    if parent is None: continue
    if name.endswith('LowerArm'):
        x=norm(np.cross(norm(end-start),[0,0,1])); secondary=np.array([0,0,1.]); limits=[0,120,0,0]; mode='XYAndZ'; dofs=['Limited','Locked','Locked']; sign='positive X bends forearm toward character forward'
    elif name.endswith('LowerLeg'):
        x=np.array([1.,0,0]); secondary=np.array([0,1.,0]); limits=[0,105,0,0]; mode='XYAndZ'; dofs=['Limited','Locked','Locked']; sign='positive X bends shin backward'
    elif name in ('UpperTorso','Head') or name.endswith('Foot'):
        x=np.array([1.,0,0]); secondary=np.array([0,1.,0]); mode='Slerp'; dofs=['Limited']*3
        limits=[-25,35,25,20] if name=='UpperTorso' else [-30,35,55,25] if name=='Head' else [-20,30,12,15]
        sign='positive X forward torso/down head/plantar ankle; positive Y right yaw; positive Z left roll'
    else:
        x=norm(end-start); secondary=np.array([0,0,1.]); mode='Slerp'; dofs=['Limited']*3
        limits=[-65,65,110,110] if name.endswith('UpperArm') else [-35,35,30,30] if name.endswith('Hand') else [-25,25,65,65]
        lateral='toward body/downward' if name.startswith('Left') else 'away from body/upward'
        sign='positive X right-hand twist about segment; positive Z bends segment toward projected character forward; positive Y bends '+lateral+' for arms (opposite side reverses); verify numeric basis for hip'
    y=norm(secondary-x*np.dot(x,secondary)); z=np.cross(x,y); basis=np.column_stack((x,y,z))
    parent_origin=next(vec(r['origin_world_bind_m']) for r in body_rows if r['id']==parent)
    frames.append({'id':parent+'__'+name,'child':name,'parent':parent,'world_pivot_m':start.tolist(),
       'anchor_local_m':[0,0,0],'connected_anchor_local_m':(start-parent_origin).tolist(),
       'axis':x.tolist(),'secondary_axis':y.tolist(),'joint_to_child_basis_columns':basis.tolist(),
       'basis_layout':'3x3 row-major matrix; columns X,Y,Z','determinant':float(np.linalg.det(basis)),
       'configuredInWorldSpace':False,'swapBodies':False,'autoConfigureConnectedAnchor':False,
       'linear_motion':['Locked']*3,'angular_motion':dofs,'drive_mode':mode,'useAcceleration':False,
       'hard_limit_degrees':dict(zip(['lowX','highX','Y','Z'],limits)),
       'desired_envelope':'Must be narrower than validated deformation envelope; per-action tuning Phase03/04',
       'sign_convention':sign,'classification':'PROVISIONAL','target_formula':'inv(J)*inv(Rd)*R0*J'})
dump('Physics_Body_Candidates',{'selected':'Balanced15','total_mass_kg':12,'bodies':body_rows,
 'alternatives':[{'id':'Minimal11','bodies':11,'joints':10,'merge':['Hand+LowerArm','Foot+LowerLeg'],'tradeoff':'No independent wrists or ankles'},
 {'id':'Balanced15','bodies':15,'joints':14,'merge':['Spine+Chest'],'tradeoff':'Preserves hands/feet; less torso articulation'},
 {'id':'Full16','bodies':16,'joints':15,'merge':[],'tradeoff':'Extra torso articulation/constraint'},
 {'id':'ShortLeg13','bodies':13,'joints':12,'merge':['Spine+Chest','Foot+LowerLeg'],'tradeoff':'Fallback loses ankle DOF'}]})
dump('Joint_Frame_Contract',{'frames':frames,'initial_body_rotation':'character identity; collider children align to segments',
 'R0':'inv(parentBind)*childBind','Rd':'inv(parentDesired)*childDesired','J':'joint-to-child rotation',
 'target':'inv(J)*inv(Rd)*R0*J','inverse':'R0*J*inv(target)*inv(J)',
 'initialization':'Place/synchronize both body transforms before adding ConfigurableJoint. Validated by failed/fixed spike.'})
owners=[]
axis_map={b['name']:b for b in json.loads(read(PRIOR/'Character_Bone_Axis_Mapping.json'))['bones']}
for name in bones:
    owner='Pelvis' if name in ('Root','Hips') else 'UpperTorso' if name in ('Spine','Chest') else name if name in body_ids else None
    k=None
    if owner:
        physical=np.eye(4);physical[:3,3]=next(vec(r['origin_world_bind_m']) for r in body_rows if r['id']==owner)
        k=(np.linalg.inv(physical)@np.array(axis_map[name]['unity_rest_world_matrix'],dtype=float)).tolist()
    owners.append({'bone':name,'parent':parents[name],'physical_owner':owner,'writer':'DeformationPresenter','derived_bind_offset_K':k,
      'method':'Wphysical*K then inverse(actual visual parent)' if owner else 'imported local rest' if 'Clavicle' in name else 'visual spring under mapped parent',
      'target_owner':'PoseResolver' if owner else 'none','corrective_writer':'CorrectiveEvaluator','runtime_verified':False})
dump('Bone_Ownership_Matrix',owners)

modules=[
 ('HumanIntentAdapter','Intent','devices/UI gate','CharacterIntent','no physics','Update'),
 ('BotIntentAdapter','Intent','bot decision/actor snapshot','CharacterIntent','no physics','decision cadence'),
 ('GameplayRequestAdapter','Intent','damage/map/ability rules','ExternalRequest','no physics','queue'),
 ('ActionStateCoordinator','ActionState','intent/feedback','parallel states','state only','fixed'),
 ('LocomotionPlanner','ProceduralMotion','speed/support/gait phase','leg targets','target only','fixed'),
 ('JumpPlanner','ProceduralMotion','jump edge/support','one takeoff request','target only','fixed'),
 ('LeftArmController','ProceduralMotion','left intent/grip','left targets','target only','fixed'),
 ('RightArmController','ProceduralMotion','right intent/grip','right targets','target only','fixed'),
 ('PoseResolver','ProceduralMotion','all target contributions','DesiredPoseBuffer','single target composer','fixed'),
 ('BalanceController','ActivePhysicalControl','contacts/COM/tilt','bounded balance commands','command only','fixed'),
 ('MotorAssistance','ActivePhysicalControl','desired velocity/feedback','bounded force/torque','command only','fixed'),
 ('MuscleResolver','ActivePhysicalControl','state/pose/profiles','joint targets/gains','command only','fixed'),
 ('GripCoordinator','ActivePhysicalControl','grip requests/contacts','constraint commands','no direct external writes','fixed'),
 ('ExternalConstraintRegistry','Physics','map seat/chain requests','validated opaque body endpoint leases','through simulation boundary','lifecycle/fixed'),
 ('CharacterSimulation','Physics','resolved commands','body/constraint writes','sole physical writer','fixed'),
 ('PhysicsFeedbackCollector','Physics','collision callbacks/body samples','completed tick feedback','buffer only','post physics/next fixed'),
 ('CharacterLifecycle','Physics','spawn/reset/disable','exclusive reset transaction','mutually exclusive lease','lifecycle'),
 ('DeformationPresenter','Deformation','presented physical poses/K','22 bone locals','sole bone writer','LateUpdate'),
 ('CorrectiveEvaluator','Deformation','final displayed local pose/source drivers','72 weights','sole shape writer','after mapping'),
 ('TailPresentation','Presentation','actual pelvis dynamics','tail local contribution','through presenter','render'),
 ('CameraAndSockets','Presentation','presented actor pose','camera/VFX/UI anchors','visual only','after mapping'),
 ('CharacterProfileValidator','Authoring','profiles/source hashes','rig artifact validation','editor only','generation'),
 ('CharacterDiagnostics','Diagnostics','read-only samples','counters/reports','no control writes','sampled'),
 ('NetworkAuthorityAdapter','Network','intent/snapshots/island IDs','authoritative requests/snapshots','not a second writer','future network tick')]
dump('Architecture_Module_Inventory',[dict(zip(['id','layer','inputs','outputs','authority','cadence'],m),implementation='NOT IMPLEMENTED') for m in modules])
dump('Physics_Ownership_Matrix',[{'resource':r,'writer':w,'exceptions':ex,'forbidden':bad} for r,w,ex,bad in [
 ('dynamic pose/velocity','PhysX','Lifecycle disabled reset','Animator, motor direct velocity, NetworkTransform'),
 ('forces/torques/joint drives','CharacterSimulation','none','individual controllers writing Rigidbody'),
 ('grip constraint lifecycle','CharacterSimulation via GripCoordinator','Lifecycle teardown lease','visual parenting'),
 ('desired pose','PoseResolver','preview isolated only','multiple bone writers'),
 ('visual bones','DeformationPresenter','isolated preview','Animator + physical mapping together'),
 ('blendshape weights','CorrectiveEvaluator','neutral lifecycle before presentation','animation keys plus evaluator'),
 ('global physics settings','project configuration','explicit future approved migration','per-character IgnoreLayerCollision initialization')]])
collisions=[]
for i,a in enumerate(body_ids):
    for b in body_ids[i+1:]:
        adjacent=any(f['child']==a and f['parent']==b or f['child']==b and f['parent']==a for f in frames)
        collisions.append({'a':a,'b':b,'collides':not adjacent,'reason':'structurally adjacent' if adjacent else 'nonadjacent physical self contact','symmetric':True})
dump('Collision_Policy_Matrix',{'same_actor_pairs':collisions,'world':'all bodies collide','other_actor':'all physical body pairs collide',
 'UI_visuals':'no collision','triggers':'actor identity routed through body registry','held_object':'specific hand pairs ignored by reference-counted lease',
 'runtime_global_layer_mutation':False,'neutral_overlap_test':'REQUIRES_PROTOTYPE_TUNING'})

profiles=['Relaxed','Locomotion','Jump','Punch','Grab','Lift','Stunned','KO','Recovery']
muscle_fields=[('kp','float','N*m/rad','>=0'),('kd','float','N*m*s/rad','>=0'),('torqueCap','float','N*m','finite >0 when active'),
 ('targetSlew','float','rad/s','finite >0'),('rampSeconds','float','s','>= fixedDelta'),('angularSpeedGuard','float','rad/s','finite >0')]
dump('Muscle_Profile_Schema',{'fields':[dict(zip(['name','type','unit','validation'],f)) for f in muscle_fields],
 'profiles':[{'id':p,'values':None,'classification':'REQUIRES_PROTOTYPE_TUNING'} for p in profiles],
 'force_mode':True,'single_axis_initial_damping':'2*zeta*sqrt(kp*Ieff), heuristic only',
 'spike_gains_are_not_production':True})
arm_states=['Relaxed','PunchWindup','Strike','PunchRecovery','GrabReach','GrabHold','Lift','Release','Disabled']
matrix=[]
for l in arm_states:
    for r in arm_states:
        rule='independent chains; bounded shared torso/effort'
        if l=='Lift' and r=='Lift':rule='same object: coordinate load; different objects: reject coordinated lift'
        if 'Disabled' in (l,r):rule='disabled arm produces no action; other arm only if global state permits'
        matrix.append({'left':l,'right':r,'compatible':True,'condition':rule})
dump('Arm_Action_Compatibility_Matrix',{'cross_arm_states':matrix,'same_hand':'Attached grip blocks Punch until Release completes',
 'global_overrides':{'Disabled':'both disabled, release all','KO':'release all, passive','Stunned':'reject new strike; finite reduced hold until timeout/break'},
 'examples':['Run+LeftGrab+RightPunch','Jump+Grab','Run+Lift','LeftRelease+RightHold'],
 'policy_status':'PROVISIONAL_GAMEPLAY_POLICY_NOT_CURRENT_V20_BEHAVIOR'})
dump('Action_State_Contract',{'global':['Alive','Stunned','KO','Recovering','Disabled'],
 'locomotion':['SupportedIdle','Run','Takeoff','Airborne','Landing','Unstable'],'left_arm':arm_states,'right_arm':arm_states,
 'grip':['None','Candidate','PendingAuthority','Attached','Breaking','Released'],
 'priority':['LifecycleAuthority','KO_Disabled','Stun','GripSafety','PerArmRequest','Locomotion','Relaxation'],
 'clock':'fixed simulation ticks','idempotency':'actor generation + sequence ID','one_run_gait':True,
 'arm_transitions':[
  {'from':'Relaxed','to':'PunchWindup','guard':'accepted punch edge; no attached grip; global Alive','effect':'allocate strike ID; ramp muscle'},
  {'from':'PunchWindup','to':'Strike','guard':'windup timer reached and request still valid','effect':'open physical hit window'},
  {'from':'Strike','to':'PunchRecovery','guard':'strike window expired or interrupted','effect':'close hit window; preserve dedup ledger'},
  {'from':'PunchRecovery','to':'Relaxed','guard':'recovery timer complete','effect':'ramp relaxed target; do not reset legs'},
  {'from':'Relaxed','to':'GrabReach','guard':'grab held and no grip','effect':'acquire reachable candidate, no teleport'},
  {'from':'GrabReach','to':'GrabHold','guard':'authority accepts actual contact attachment','effect':'create grip through coordinator once'},
  {'from':'GrabReach','to':'Relaxed','guard':'input release or timeout/no candidate','effect':'clear candidate'},
  {'from':'GrabHold','to':'Lift','guard':'lift request and valid shared-object/load policy','effect':'raise hand targets within finite effort'},
  {'from':'GrabHold or Lift','to':'Release','guard':'release/break/target loss','effect':'close grip and release ignore leases once'},
  {'from':'Release','to':'Relaxed','guard':'cleanup acknowledged','effect':'clear grip ID'},
  {'from':'Any','to':'Disabled','guard':'global KO/Disabled or arm unavailable','effect':'close hit window and release grip; disable spring per profile'}],
 'locomotion_transitions':[
  ['SupportedIdle','Run','nonzero move intent; support valid'],['Run','SupportedIdle','speed/intent below stop hysteresis'],
  ['SupportedIdle or Run','Takeoff','eligible unconsumed jump edge'],['Takeoff','Airborne','one launch issued; support lost'],
  ['Airborne','Landing','qualified actual downward contact'],['Landing','SupportedIdle or Run','support stable; landing compliance elapsed'],
  ['Supported state','Unstable','support/load/tilt outside budget'],['Unstable','Airborne or SupportedIdle','actual support recovery/loss']],
 'global_transitions':[['Alive','Stunned','accepted nonlethal hit'],['Alive or Stunned','KO','health/knockout rule'],
 ['KO','Recovering','recovery authorized and support conditions'],['Recovering','Alive','finite muscle ramp + stability gate'],
 ['Any','Disabled','lifecycle/authority loss'],['Disabled','Alive','validated initialization transaction']],
 'timer_values':'profile seconds; REQUIRES_PROTOTYPE_TUNING; never Animator normalizedTime'})

runtime=[
 ('CharacterIntent','Human/BotIntentAdapter','StateCoordinator','Update to fixed mailbox','latest held values + bounded edge queue',
  [('moveWorld','Vector3','normalized world XZ'),('facingWorld','Vector3','normalized world XZ'),('jumpSequence','uint','monotonic ID'),('leftAction','enum','request'),('rightAction','enum','request'),('issuedTick','ulong','simulation tick')]),
 ('PhysicsFeedback','Collector','State/Balance/Locomotion','completed tick','double buffer',
  [('tick','ulong','completed tick'),('bodyPose','Pose[15]','world metres/unit quaternion'),('linearVelocity','Vector3[15]','m/s world'),('angularVelocity','Vector3[15]','rad/s world'),('contacts','Contact[capacity]','world metres/normal/N*s'),('overflow','uint','count')]),
 ('DesiredPoseBuffer','PoseResolver','MuscleResolver','fixed','per instance reusable',
  [('bodyRotation','Quaternion[15]','character frame normalized'),('muscleProfile','enum[14]','profile ID'),('activation','float[14]','0..1'),('tick','ulong','current tick')]),
 ('PhysicalCommands','ControlResolvers','CharacterSimulation','fixed','clear once per tick',
  [('jointTarget','Quaternion[14]','joint frame'),('force','Vector3[15]','N world'),('torque','Vector3[15]','N*m world'),('impulseRequests','Impulse[capacity]','N*s world point + unique ID')]),
 ('GripRuntime','GripCoordinator','Simulation/Network','fixed','until release/actor generation changes',
  [('id','ulong','unique grip ID'),('ownerGeneration','uint','generation'),('handBody','BodyId','registry ID'),('targetBody','BodyId','authority island ID'),('anchors','Vector3[2]','local metres'),('ignoreLease','uint','ref-counted handle')]),
 ('ActorPoseSnapshot','Simulation','Gameplay/CameraAdapter','completed tick and render adapter','read only',
  [('position','Vector3','world pelvis metres'),('supportVelocity','Vector3','m/s world'),('facing','Quaternion','world'),('state','enum','global state'),('generation','uint','identity lifetime')]),
 ('PresentedPose','Presenter','CorrectiveEvaluator/Sockets','render','same-frame immutable view',
  [('locals','Pose[22]','actual visual parent local'),('frame','ulong','presentation frame'),('sourceTicks','ulong[2]','interpolation samples')])]
dump('Runtime_Data_Contracts',[{'name':n,'writer':w,'consumers':c,'cadence':cad,'lifetime':life,
 'fields':[{'name':fn,'type':ft,'unit_frame':unit,'validation':'finite vectors; normalized quaternions; valid IDs/counts; monotonic stamps'} for fn,ft,unit in fields]} for n,w,c,cad,life,fields in runtime])
dump('Configuration_Schema',{'source_of_truth':'immutable ScriptableObject profiles, not mutable prefab overrides','generator_artifact':'profile hash + source lock hash + schema/generator version',
 'profiles':{'Rig':{'body_ids':body_ids,'mass_total_kg':12,'collider_fit':'provisional seeds','source_hash':'required'},
 'JointFrames':{'table':'Joint_Frame_Contract.json','anchor_unit':'m','limits_unit':'degrees'},
 'Muscles':{'schema':'Muscle_Profile_Schema.json','production_gains':None},
 'MotorBalance':{'horizontalForceCap_N':None,'uprightTorqueCap_Nm':None,'turnTorqueCap_Nm':None,'impactYieldSeconds':None,'airControlCap_N':None},
 'Locomotion':{'runSpeed_m_s':None,'stepFrequency_Hz':None,'stride_m':None,'clearance_m':None,'jumpImpulseCap_Ns':None},
 'ArmActions':{'durations_s':None,'reachLimit_m':None,'hitSpeedThreshold_m_s':None},
 'Grip':{'breakForce_N':None,'breakTorque_Nm':None,'separationTolerance_m':None,'sharedEffortCap_Nm':None},
 'Collision':{'pairs':'Collision_Policy_Matrix.json','friction':'requires prototype tuning'},
 'Deformation':{'visualBones':22,'correctiveNames':72,'bindOffsets':'derived at construction','driverMapHash':'required'}},
 'null_semantics':'REQUIRES_PROTOTYPE_TUNING, never interpreted as zero','runtime_asset_mutation':False,
 'validation':['finite values','unit scale','hash match','valid unique IDs','positive mass','lower<=upper','no frame determinant <=0','no missing corrective']})
dump('Runtime_Execution_Contract',{'fixedDelta_s':{'value':.02,'classification':'MEASURED'},'global_simulation':'automatic FixedUpdate unchanged',
 'fixed_sequence':['seal feedback n-1','consume intent edges once','lifecycle/state','support/balance','procedural targets','compose pose','resolve muscles/assistance/grips','single writer commits','Unity physics n','callbacks collect n'],
 'render_sequence':['physical presented pose (one interpolation)','world-bind mapping','clavicle/tail contributions','final locals','72 correctives','sockets/UI/camera'],
 'collision_callback':'collect only; no second controller','remote_policy':'snapshot interpolation replaces Unity Rigidbody interpolation',
 'instrumented_project_runtime':'NOT VERIFIED'})

# Source inventory: exact textual declarations/writes/call sites; not a semantic C# compiler graph.
scripts={p.relative_to(ROOT).as_posix():read(p) for p in (ROOT/'Assets/_Project/Scripts').rglob('*.cs')}
targets=['CatLocomotion','CatLocomotionSettings','CatAnimationController','CatRigBones','CatActiveRagdoll','CatActiveRagdollSettings',
 'CatActiveRagdollPoseRestorer','CatSecondaryMotion','CatCombatPose','CatPlayerController','CatPlayerCombat','CatCombatant',
 'CatSkinController','CatSkinDefinition','CatGearController','CatGearDefinition','LocalParticipantSpawner','LocalMatchActor',
 'CatBotController','CinemachineCameraDirector','InventoryBootstrap','LocalSkinInventoryBootstrap','LocalMatchSession','CharacterBoneRegistry',
 'WaterTowerChain','RocketJumpPad','RocketRoundController','CauldronWaterInteractor','PirateCannonball','GrinderMechanism','CauldronTiles']
inventory=[]
for cls in targets:
    matches=[(p,t) for p,t in scripts.items() if Path(p).stem==cls]
    if not matches:continue
    path,source=matches[0]; lines=source.splitlines()
    def lines_matching(pattern):return [{'line':i+1,'text':s.strip()} for i,s in enumerate(lines) if re.search(pattern,s)]
    calls=[]
    for p,t in scripts.items():
        if p==path:continue
        hits=[i+1 for i,s in enumerate(t.splitlines()) if re.search(r'\b'+cls+r'\b',s)]
        if hits:calls.append({'path':p,'lines':hits})
    meta=ROOT/(path+'.meta'); guid=re.search(r'guid: (\w+)',read(meta)).group(1) if meta.exists() else None
    assets=[]
    if guid:
        for p in list((ROOT/'Assets/_Project/Prefabs').rglob('*.prefab'))+list((ROOT/'Assets/_Project/Scenes').rglob('*.unity')):
            hits=[i+1 for i,s in enumerate(read(p).splitlines()) if guid in s]
            if hits:assets.append({'path':p.relative_to(ROOT).as_posix(),'lines':hits})
    inventory.append({'class':cls,'path':path,'sha256':digest(ROOT/path),'line_count':len(lines),
       'serialized':lines_matching(r'\[SerializeField|private (Cat|Animator|Rigidbody|CapsuleCollider)'),
       'api_and_events':lines_matching(r'\bpublic\b|\bevent\b'),
       'update_and_lifecycle':lines_matching(r'\b(Awake|Start|Update|FixedUpdate|LateUpdate|OnEnable|OnDisable|OnDestroy)\s*\('),
       'write_candidates':lines_matching(r'AddForce|AddTorque|MovePosition|MoveRotation|SetPositionAndRotation|\.linearVelocity\s*=|\.rotation\s*=|\.localRotation\s*=|\.position\s*=|\.isKinematic\s*=|IgnoreCollision|IgnoreLayerCollision|SetBlendShapeWeight'),
       'textual_dependencies':sorted({other for other in targets if other!=cls and re.search(r'\b'+other+r'\b',source)}),
       'textual_callers':calls,'direct_serialized_asset_references':assets,'classification':'CONFIRMED_TEXTUAL_EVIDENCE',
       'limitation':'Regex line evidence, not exhaustive polymorphic call graph or runtime execution proof'})
dump('Legacy_Dependency_Map',{'inventory':inventory,'existing_asset_database_map':'Evidence/Character_Dependency_Map.json',
 'network_search':{'scope':'Assets/_Project/Scripts and Packages/manifest.json','tokens':['Netcode','NetworkBehaviour','Mirror','Photon','FishNet','UnityTransport'],'finding':'NOT_OBSERVED'},
 'assembly_definitions':[{ 'path':p.relative_to(ROOT).as_posix(),'content':json.loads(read(p))} for p in (ROOT/'Assets/_Project').rglob('*.asmdef')]},'MEASURED')

# Deliberate migration decisions, not a blanket rewrite verdict.
decisions={
 'CatLocomotion':('REPLACE','Capsule velocity/rotation motor','ICharacterIntentSink + bounded physical motor','Root velocity erases interaction response; direct Warp must become whole-rig lifecycle','Run/Jump/bounce/traction/warp parity'),
 'CatLocomotionSettings':('ADAPT','Validated movement tuning asset','Split motor/gait/balance profiles; keep reference intent speeds','Old units/gains are not interchangeable','Profile unit/hash validation'),
 'CatAnimationController':('RETIRE','Legacy clip selection and preview timing','Keep isolated V20 preview; remove from R06 physical play','Animator cannot share visual bone authority','No duplicate writer; preview still works'),
 'CatRigBones':('ADAPT','Generic/Humanoid bone lookup','Use explicit CharacterBoneRegistry cached binding','Already Generic-compatible; not a proven Humanoid blocker','22 exact names and parent map'),
 'CatActiveRagdoll':('REPLACE','Capsule-following visual puppet','15-body authoritative tree and simulation coordinator','Kinematic wrists and world-position tracking conflict with target design','Passive/drive/contact/impulse gates'),
 'CatActiveRagdollSettings':('REPLACE','Presentation puppet acceleration settings','Typed physical force/muscle profiles','Different authority and units; do not copy gains','Mass/gain/limits units validated'),
 'CatActiveRagdollPoseRestorer':('RETIRE','Restores previous animation locals','Not present on candidate; single writer needs no restore cycle','Can overwrite mapped actual pose','Writer instrumentation'),
 'CatSecondaryMotion':('REFACTOR','Visual torso/arm/tail springs','Physical soft arms; retain only visual-tail math where useful','Restoring arm rotations after physics violates ownership','Arm passive/soft/medium/strong trials'),
 'CatCombatPose':('REFACTOR','LateUpdate procedural punch/torso bone writes','Reuse reach timing as target generator, never bone writer','Existing arm geometry/look reference useful, old rest offsets unsafe','Independent arm combinations'),
 'CatPlayerController':('ADAPT','Human input/UI/camera modes','Intent adapter; lifecycle and preview interfaces','Concrete motor/animation dependencies','Focus/UI-block/keyboard/mouse parity'),
 'CatPlayerCombat':('REFACTOR','Exclusive action timers, abilities, hit cone','Separate action state, game rules and physical requests','Update velocity writes and hit cone duplicate physical contacts','Cooldown/abilities/hit dedup/independent hands'),
 'CatCombatant':('REFACTOR','Health/status/hold/respawn','Keep health/attribution/events; extract physical grip/lifecycle','Kinematic hold and capsule API assumptions','Health/KO/grab/release/respawn/ring-out'),
 'CatSkinController':('ADAPT','Inventory-driven materials/detail renderers','R06 compatibility catalog keyed by mesh contract version','CompatibleMesh equality currently rejects R06','Equip/unequip/load-cancel/default-fallback'),
 'CatSkinDefinition':('ADAPT','Skin identity and old mesh binding','Keep item IDs; new R06 material/detail binding metadata','Name match does not prove bindpose compatibility','Every approved skin on R06'),
 'CatGearController':('ADAPT','Slot renderers and bone-name mapping','Preserve slot/event flow; validate R06 bindpose assets','Old bindposes cannot be corrected by name lookup','Gear attach, deformation, bounds and release'),
 'CatGearDefinition':('ADAPT','Gear mesh/material/bones/transform','Versioned compatible R06 gear resources','Rest-space/scale assumptions','Per-gear bind and clipping review'),
 'LocalParticipantSpawner':('ADAPT','Roster spawn and bot reuse','Actor factory/lifecycle interface','ReadyHold currently suspends capsule motor','Lobby/match/respawn/pool reuse'),
 'LocalMatchActor':('ADAPT','Participant ID and concrete motor handle','Keep identity/team; expose read-only actor pose/lifecycle','Transform points to stable container in target design','Ring-out/camera/map reference correctness'),
 'CatBotController':('ADAPT','Decisions/navigation/target selection','Same decisions emit shared intent contract','Concrete movement/combat APIs and root position','Bots run/jump/fight with no player input'),
 'CinemachineCameraDirector':('ADAPT','Lobby/match/spectator camera routing','Follow presentation anchor via actor adapter','Root transform no longer follows COM','Lobby/match/spectator/KO camera'),
 'InventoryBootstrap':('KEEP','Inventory/UI/service composition','Preserve services; inject candidate appearance adapter at migration','Discovery of old controller needs boundary update','Inventory persistence and previews'),
 'LocalSkinInventoryBootstrap':('ADAPT','Profile inventory binds skin/gear','Bind candidate visual adapter, no physics in preview','Serialized old visual component refs','Appearance binding and unsubscribe'),
 'LocalMatchSession':('ADAPT','Local server/client composition','Preserve match rules; read actor snapshot adapters','Authoritative domain is not a network physics transport','Map switch/countdown/elimination/win'),
 'CharacterBoneRegistry':('KEEP','Explicit imported 22-bone validation','Extend read-only mapping data outside the locked prefab if needed','No physics ownership currently','Missing/duplicate/parent/hash checks'),
 'WaterTowerChain':('ADAPT','Physical chain links between two actor root bodies','Coordinator-managed external constraints to approved pelvis anchors','Legacy Motor.Body/root-local anchors and infinite break force; shared authority island required','Duo chain pull, release-before-respawn, map unload'),
 'RocketJumpPad':('ADAPT','Capsule-bottom spring pad detection','Support footprint plus one launch request','Capsule bounds and motor velocity assumptions','Pad edge/fast descent/duplicate jump arbitration'),
 'RocketRoundController':('REFACTOR','Seat capture, held root motion and ejection','External seat constraint/lease plus lifecycle and launch requests','Direct MovePosition, suspension and velocity writes','Board/hit/eject/KO/launch/map unload'),
 'CauldronWaterInteractor':('ADAPT','Capsule/motor water sensing','Body registry and actor support/volume query','Root capsule and warp callback assumptions','Enter/leave/water reset and KO'),
 'PirateCannonball':('ADAPT','Projectile sweep and hit impulse','Actor ID hit request once with physical body point','Direct fallback Body.AddForce and child-collider identity','Multi-collider dedup, immunity and knockback'),
 'GrinderMechanism':('ADAPT','Rotors test actor root body contact','Body registry resolves any physical body to actor ID','Single Motor.Body equality misses limb contacts','Limb contact, no duplicate elimination'),
 'CauldronTiles':('ADAPT','Tile detects actor root Rigidbody','Actor ID dedup across physical body contacts','Single Motor.Body equality','Multi-foot/body tile contact and elimination')}
migration=[]
for row in inventory:
    cls=row['class']; decision,responsibility,target,risk,tests=decisions[cls]
    migration.append({'id':cls,'decision':decision,'current_responsibility':responsibility,'target_contract':target,
       'evidence_path':row['path'],'risk':risk,'dependencies':row['textual_dependencies'],'regression_tests':tests,
       'rollback':'Select unchanged legacy factory/prefabs and old binding catalog; never delete original',
       'phase':14 if 'Skin' in cls or 'Gear' in cls or cls=='InventoryBootstrap' else 13 if '/Maps/' in row['path'] or cls in ('LocalMatchSession','LocalMatchActor','LocalParticipantSpawner','CatBotController','CatPlayerController','CinemachineCameraDirector') else 2 if cls=='CharacterBoneRegistry' else 3 if 'Ragdoll' in cls or 'Locomotion' in cls else 9,
       'confidence':'CONFIRMED source behavior; target migration NOT VERIFIED'})
dump('Legacy_Migration_Matrix',migration,'DERIVED')
audit=['# Legacy source code audit','',
 'Scope: exact source lines plus serialized references. These are current source facts, not a claim that every branch was exercised. Full declarations, callers, serialized fields and write candidates are in `Legacy_Dependency_Map.json`. Prior AssetDatabase dependency evidence is preserved separately. No production fixes applied.',
 '', 'Review grade: **B for preserving separable gameplay responsibilities; C as a fit for the new physics-first target**. This is a scoped architecture assessment, not a measured performance score. Initialization caches, input separation, nonalloc ray buffers, event cleanup and pooled bots are useful existing work. A presentation-only puppet is not inherently a bug; it is incompatible with the newly requested authority model.','']
for row,m in zip(inventory,migration):
    audit.extend([f"## {row['class']} — {m['decision']}",'',f"Source: `{row['path']}`; SHA-256 `{row['sha256']}`.",
       f"Responsibility: {m['current_responsibility']}. Target: {m['target_contract']}.",
       f"Risk: {m['risk']}. Verification: {m['regression_tests']}. Rollback: {m['rollback']}.",
       'Dependencies: '+(', '.join(row['textual_dependencies']) or 'none among audited target classes')+'.',
       'Update/lifecycle lines: '+', '.join(str(x['line']) for x in row['update_and_lifecycle'])+'.',
       'Direct prefab/scene references: '+('; '.join(x['path']+':'+','.join(map(str,x['lines'])) for x in row['direct_serialized_asset_references']) or 'none directly; may be runtime-created or indirectly referenced')+'.',''])
    for hit in row['write_candidates'][:14]:audit.append(f"- CONFIRMED `{row['path']}:{hit['line']}`: `{hit['text']}`")
    audit.append('')
write('Legacy_Source_Code_Audit.md','\n'.join(audit))
table=['# Selective legacy migration matrix','','Full dependencies, rollback and confidence are in the matching JSON. All changes below are future work; old code is retained.','','| Component | Decision | Target contract | Required regression |','|---|---|---|---|']
for m in migration:table.append(f"| {m['id']} | {m['decision']} | {m['target_contract']} | {m['regression_tests']} |")
write('Legacy_Migration_Matrix.md','\n'.join(table))

phases=[
 (2,'Passive physics rig','construction profiles, frame contract, anatomy','candidate 15 bodies / 14 joints, no drives, primitive colliders, local collision pairs, lifecycle reset','15/14 tree; anchor and collider fit; stable passive drop/impulse; no source change'),
 (3,'Joint targets and muscles','Phase02 + conversion spike','finite drives, gains, ramps and diagnostics','direction/neutral/mirror/parent rotation pass; bounded energy/saturation'),
 (4,'Mapping and corrective parity','Phase03 + source driver/basis evidence','22-bone actual pose mapper + 72 evaluator + clavicle decision','golden activation/geometry parity; visual seam and compression review'),
 (5,'Standing and balance','Phase04 + contact feedback','support detector, bounded upright and velocity assistance','support/COM/slip/fall/impact tests'),
 (6,'Soft arms','Phase05','passive/soft/medium/strong comparison','natural lag and damping without kinematic tracking'),
 (7,'Procedural Run','Phase05/06','one continuous gait, start/stop/turn/strafe','speed/foot slip/support consistency'),
 (8,'Procedural Jump','Phase07','one-shot launch, flight, compliant landing','no duplicated impulse; support and moving platform tests'),
 (9,'Independent arm actions','Phase06/08','per-arm punch/reach/recovery + contact hits','run-left-grab-right-punch and hit dedup'),
 (10,'Physical Grip and Lift','Phase09','compliant hand constraints, loops and cleanup','two-hand same object; heavy object failure; break/release'),
 (11,'Combined actions','Phase10','parallel state arbitration stress suite','all compatibility combinations and global overrides'),
 (12,'Motion/visual polish','Phase11','tuning only within approved envelopes','human front/side/back/3quarter video review + quantitative budgets'),
 (13,'Gameplay migration','Phase12','player/bot/camera/map/combat adapters','full lobby/match/ring-out/respawn regression; old factory fallback'),
 (14,'Skin/cosmetic migration','Phase13','versioned R06 materials/gear/detail catalog','equip/save/load/preview and bindpose/clipping validation'),
 (15,'Network authority','Phase10 contracts; Phase14 integration','selected transport adapter and authoritative islands','latency/loss/reconnect/grip ownership tests'),
 (16,'Production cutover','Phase13/14/15 or explicit offline release scope','staged factory switch and rollback rehearsal','approved gameplay/visual/performance/network gates; no legacy deletion')]
metrics=[
 ('AnchorDrift','max norm(Wc*a-Wp*b)','m','15 bodies drop from 1 m and 10 N*s impulse','50Hz','10 s each','<=0.01 steady; <=0.03 transient','limits visible dislocation; provisional until first controlled baseline'),
 ('Nonfinite','count NaN/Inf transforms or velocities','count','all tests','each fixed tick','60 s','0','hard safety invariant'),
 ('CollisionPenetration','ComputePenetration depth for enabled pairs','m','neutral and folded/passive resting poses','50Hz','10 s','<=0.01 after settling; no persistent >0.02','visual/contact risk, provisional'),
 ('PassiveSettling','total kinetic energy trend after last contact impulse','J','drop on level plane, drives off','50Hz','20 s','no sustained energy growth over last 5 s','detect explosions; no exact final energy fabricated'),
 ('PoseError','quaternion angle of actual relative vs desired','degrees','single joint neutral +/-axes and compound','50Hz','6 s','<0.25 at final in isolated spike','fixed before test; not full-ragdoll tracking target'),
 ('FootSlip','stance point tangential displacement relative platform','m','run/stop/turn','50Hz','30 s','<=0.05 per stance','provisional readability target'),
 ('SupportError','false grounded/airborne classifications against known contact fixture','count','walls/edges/jump/platform','50Hz','30 s','0 known-wall false positives','support correctness'),
 ('CorrectiveActivation','max abs(runtime-source activation)','unitless','source golden poses + ramp knots/wrap','every pose','full golden set','<=0.001','provisional parity gate'),
 ('SkinParity','max corresponding skinned vertex distance','m','covered Blender golden poses','every pose','full golden set','<=0.0001','preserves previous import tolerance; visual gate separate'),
 ('GripDrift','distance between hand/object anchor worlds','m','one/two hands and heavy load','50Hz','30 s','<=0.03 supported load or explicit break','provisional; never infinite grip'),
 ('InputDedup','accepted launch/hit event count per sequence/target','count','0/1/many fixed ticks per render','each tick','1000 inputs','exactly one eligible event','hard determinism of command consumption, not PhysX lockstep'),
 ('WriterConflict','distinct writers per protected resource/tick','count','all candidate scenarios','each tick/frame','60 s','<=1 normal writer','hard ownership invariant'),
 ('GC','managed allocation per steady coordinator/presentation tick','bytes','1/2/4/8 actors, warmed caches','ProfilerRecorder','60 s after 10 s warmup','0 within own steady hot paths','gate excludes spawn/load and engine/editor allocations'),
 ('CPU','p50/p95/p99 main-thread physics/controller/deformation milliseconds','ms','1/2/4/8 characters with 0/2/8 grips','ProfilerRecorder','60 s x3','freeze target-hardware budget before tuning; not yet measured','requires declared hardware/build/render budget'),
 ('Memory','shared mesh/texture versus per-instance rig/shape buffers','bytes','1/2/4/8 actors','memory snapshot','after warmup','no growth after 100 spawn/despawn cycles; absolute budget pending hardware','44,931,152 bytes prior Editor mesh figure is not per-actor VRAM'),
 ('Network','payload bytes/s, correction error and grip discontinuities','bytes/s,m','latency 0/50/100/200ms, loss 0/1/5%','transport counters','60 s x3','no cross-authority joint; quantitative budget set before transport spike','future transport unselected')]
metric_rows=[dict(zip(['id','definition','unit','scenario','sample_frequency','duration','threshold','rationale'],m),status='PROVISIONAL' if m[0] not in ('Nonfinite','InputDedup','WriterConflict') else 'DESIGN_INVARIANT') for m in metrics]
dump('Phase_Acceptance_Criteria',{'phases':[{'phase':p,'name':n,'inputs':i,'deliverable':o,'gate':g,'runtime_status':'NOT VERIFIED'} for p,n,i,o,g in phases],
 'metrics':metric_rows,'threshold_policy':'Freeze thresholds before each test run; failed run is retained. Any tuning threshold revision needs rationale and rerun, not retrospective pass.',
 'human_gate':'side-by-side rest and motion from Front/Side/Back/3quarter; user-approved silhouette and natural feel required'})
dump('Implementation_Dependency_Graph',{'phases':[p for p,_,_,_,_ in phases],
 'edges':[[p-1,p] for p,_,_,_,_ in phases if p>2]+[[3,4],[4,7],[10,15],[13,16],[14,16],[15,16]],
 'parallel_permission':'contracts/network spike may start early; no production cutover before relevant gates'})
write('Implementation_Roadmap.md','# Implementation roadmap\n\nNo phase implementation is claimed complete by this architecture package. Phase02 is next; no production actor switch.\n\n| Phase | Work | Inputs | Deliverable | Acceptance |\n|---|---|---|---|---|\n'+'\n'.join(f'| {p:02} | {n} | {i} | {o} | {g} |' for p,n,i,o,g in phases))
write('Diagnostics_And_Performance_Design.md','# Diagnostics, performance and acceptance\n\nInstrument body/joint IDs, tick/frame stamps, anchor errors, joint angles/limits, target errors, saturation, command budgets, COM/support, contact overflow, grip leases and corrective activations. Use cached references, reusable arrays and ring buffers; no string formatting, LINQ or hierarchy searches in steady physics/presentation. Debug gizmos are opt-in and sampled, not a shipping per-frame report generator.\n\nProfile standalone development/player builds on declared target hardware. Compare 1/2/4/8 actors and 0/2/8 grip loops with fixed render/physics conditions. Report p50/p95/p99 and environment, not a single FPS claim. Shared meshes/materials are shared costs; per-instance joint/skin/shape buffers and skinning work are separate. Camera-distance visual LOD must not disable authoritative collision or held-object simulation.\n\nAll thresholds below are gates or provisional proposals, not measured production performance.\n\n| Metric | Method / units | Scenario / duration | Threshold | Rationale |\n|---|---|---|---|---|\n'+'\n'.join(f'| {m[0]} | {m[1]} ({m[2]}) | {m[3]}; {m[4]}, {m[5]} | {m[6]} | {m[7]} |' for m in metrics)+'\n\nVisual acceptance remains independent: no unacceptable silhouette change, separated shoulder/hip seams, inversion, limb collapse or artificial arm stiffness. Existing R06 limitations must be shown, not hidden by numerical parity.')

risks=[
 ('R01','Short shin/ankle constraint crowding','high','Phase02','0.113475 m shin; collider fit not proven','fit primitives/neutral-folded tests; fallback13 only by versioned decision'),
 ('R02','Shoulder/clavicle deformation under actual physics','high','Phase04','source offset + prior conditional acceptance','exact world mapping and golden parity; visual sign-off'),
 ('R03','Rest-frame joint sign or initialization mismatch','high','Phase03','failed first spike; corrected initialization','freeze convention; rerun 15 cases + limits/contact/gravity tests'),
 ('R04','Legacy duplicate authority at migration','critical','Phase13','motor/puppet/combat bone and velocity writes','factory exclusion, writer assertions, feature rollback'),
 ('R05','Incorrect 72-driver evaluation','high','Phase04','not implemented, source drivers require basis/FCurve','source-equivalent evaluator and dense parity before Run'),
 ('R06','Two-hand grip loop instability','high','Phase10','no production prototype','compliance/shared budgets/break tests; no infinite constraint'),
 ('R07','Cosmetic old bindpose/mesh identity mismatch','high','Phase14','CompatibleMesh equality and bone-name rebinding','versioned R06 catalog; keep old inventory IDs and old assets'),
 ('R08','Gameplay root-position assumptions','high','Phase13','LocalMatchActor.Transform and map motor access','actor pose/lifecycle adapters and all map scenarios'),
 ('R09','Network interaction islands and latency','high','Phase15','transport not observed','single authority island; server hit/grip validation; snapshot tests'),
 ('R10','CPU/shape memory cost at 8 actors','medium','Phase12','prior Editor mesh loaded memory only','standalone build profiler; separate shared/per-instance costs'),
 ('R11','Merged torso loses desired bend','medium','Phase04/12','15-body design tradeoff','human review; compare Full16 without changing visual skeleton'),
 ('R12','Unapproved gameplay combinations','medium','Phase09/11','proposed independent-arm policy','playtest holding/punch/stun/jump policy; does not block passive construction')]
dump('Architecture_Risk_Register',[dict(zip(['id','risk','severity','gate','evidence','mitigation'],r),status='OPEN') for r in risks])
write('Gameplay_Regression_Risk_Register.md','# Gameplay regression risk register\n\nAll listed risks are open until the stated gate. Confirmed source constraints are not automatically runtime bugs.\n\n| ID | Risk | Severity / gate | Evidence | Mitigation |\n|---|---|---|---|---|\n'+'\n'.join(f'| {a} | {b} | {c} / {d} | {e} | {f} |' for a,b,c,d,e,f in risks))

# Concise but independently reasoned ADRs.
adr_specs=[
 ('PhysicsFirst','New game requires actual physical reactions','capsule puppet / fully animated / physical with assistance','Physical bodies authoritative; bounded assistance','Eliminates separate collision and visual worlds','More balance tuning; must allow falling','Passive/impulse/motor tests','ACCEPTED DESIGN'),
 ('ThreeRepresentations','Target and actual pose must not overwrite one skeleton','three GameObject rigs / buffers / shared Animator bones','Pose buffer + physical sibling tree + unchanged visual22','Explicit ownership without duplicate animated hierarchy','Requires bind mapping and instrumented ordering','Writer/mapping tests','ACCEPTED DESIGN'),
 ('SingleAuthority','Several existing components directly write bodies/bones','distributed MonoBehaviour writers / coordinator','One simulation writer and exclusive lifecycle lease','Auditable force and reset ownership','Coordinator needs bounded buffers not a monolith of game rules','writer count and reset tests','ACCEPTED DESIGN'),
 ('BodyDecomposition','Short legs and physical grips need deliberate layout','11 / 15 / 16 / fallback13','15 bodies, merged torso, hands and feet separate','Keeps contact affordances without extra spine joint','Ankle crowding and reduced torso bend','Phase02 fit/drop; Phase04 visual comparison','PROVISIONAL'),
 ('JointTechnology','Need explicit axes/limits/drives and grip compliance','CharacterJoint / ConfigurableJoint / ArticulationBody','ConfigurableJoint tree','Supports force-limited angular drives and separate anchors','Frame and solver tuning are not automatic','15-case spike then real chain tests','ACCEPTED DESIGN'),
 ('TargetConvention','Imported visual rest differs from physical frames','raw Euler / copied extension / derived local convention','Child joint, parent connected, local false-world, swap false, derived T','Neutral/inverse identities and real-engine tests','Initialization must precede frame capture','failed/fixed spike and per-joint direction tests','ACCEPTED DESIGN'),
 ('MotorAssistance','Game needs response without removing impacts','full physical / proxy capsule / bounded force assistance','Bounded COM/pelvis force and upright/turn torque','Practical staged locomotion with physical interactions','Excess gains can disguise nonphysical behavior','impact-yield and no-hover tests','PROVISIONAL'),
 ('ParallelStates','One exclusive combat phase prevents independent hands','single FSM / stacked clip layers / parallel state regions','Global + locomotion + independent arms + separate grips','Composes Run/Jump with hand actions deterministically','Policy for incompatible actions must be explicit','compatibility matrix + one-shot tests','ACCEPTED DESIGN'),
 ('Muscles','Active limbs should give under load','infinite tracking / force PD / acceleration PD','Finite force-mode drives with bounded ramps','Mass/load visibly matter; gains have units','Critical damping formula only a heuristic','step/impact/load/saturation sweep','PROVISIONAL'),
 ('Clavicle','22-bone skin includes nonphysical clavicles','rest / procedural compensation / physical helper','Rest initially, exact upper-arm world mapping','No extra tiny physical constraint','Possible shoulder seams require visual gate','Phase04 parity + actual shoulder movement','PROVISIONAL'),
 ('Correctives','72 source drivers are not FBX runtime behavior','ignore / approximate Unity Euler / source-equivalent evaluator','Evaluate actual presented pose through measured bases and FCurves','Preserves authored deformation intent','Branch/wrap/combined driver correctness','early Phase04 dense golden tests','ACCEPTED DESIGN'),
 ('NetworkAuthority','Shared grips cannot span contradictory physics owners','client-owned limbs / lockstep / server islands','Server/host physical interaction islands; remote snapshots','Consistent shared contacts and hit validation','Latency and transport integration remain open','Phase15 latency/loss/authority tests','ACCEPTED CONTRACT; TRANSPORT DEFERRED'),
 ('SelectiveLegacy','Current gameplay domain contains useful work','blanket rewrite / patch V20 / selective adapters','Keep domains; replace physical authority; adapt boundaries','Preserves identity without inheriting puppet limits','Regression across maps/cosmetics remains substantial','migration matrix and rollback rehearsal','ACCEPTED DESIGN'),
 ('ConfigurationSoT','Tuning duplicated across scripts/prefabs will drift','inspector defaults / mutable globals / versioned immutable profiles','Profiles generate hash-validated candidate artifacts','Reproducible configuration and per-instance runtime state','Requires schema migration and stale-artifact rejection','hash/idempotency/units validation','ACCEPTED DESIGN')]
adrs=[]
for i,(title,context,alternatives,decision,why,consequence,test,status) in enumerate(adr_specs,1):
    record={'id':f'ADR-{i:03}','title':title,'context':context,'alternatives':alternatives,'decision':decision,'rationale':why,'consequences_and_risks':consequence,'validation':test,'status':status}
    adrs.append(record)
    write(f'ADRs/ADR_{i:03}_{title}.md',f'# ADR-{i:03} — {title}\n\nStatus: {status}.\n\n## Context\n\n{context}.\n\n## Alternatives\n\n{alternatives}.\n\n## Decision and rationale\n\n{decision}. {why}.\n\n## Consequences and risks\n\n{consequence}. This is a target architecture decision, not permission to overwrite legacy production assets.\n\n## Validation\n\n{test}. See Phase_Acceptance_Criteria.json for gates and Architecture_Validation_Status.json for measured versus unverified coverage.')
dump('Architecture_Decisions',adrs)

module_table=['# Module responsibility matrix','','These are implementation boundaries, not empty components added to production. Controllers are called by one coordinator.','','| Module | Layer | Input | Output | Authority | Cadence |','|---|---|---|---|---|---|']
module_table+=['| '+' | '.join(m)+' |' for m in modules]
write('Module_Responsibility_Matrix.md','\n'.join(module_table))

# Editable Mermaid and a dependency-free SVG companion from the same graph data.
graphs={
 'System_Context': [('Human','Intent'),('Bot','Intent'),('Intent','Character'),('World','Character'),('Character','Gameplay'),('Character','Presentation'),('Server','Character')],
 'Layer_Architecture':[('Intent','ActionState'),('ActionState','ProceduralMotion'),('ProceduralMotion','ActivePhysicalControl'),('ActivePhysicalControl','Physics'),('Physics','Deformation'),('Deformation','Presentation'),('Physics','Feedback'),('Feedback','ActionState')],
 'Runtime_Component':[('IntentAdapters','Coordinator'),('Feedback','Coordinator'),('Coordinator','State'),('State','Planners'),('Planners','PoseResolver'),('PoseResolver','MuscleResolver'),('MuscleResolver','SimulationWriter'),('SimulationWriter','PhysX'),('PhysX','Feedback')],
 'Runtime_Prefab_Hierarchy':[('CharacterEntity','Simulation'),('CharacterEntity','PhysicsRig'),('CharacterEntity','VisualRoot'),('CharacterEntity','PresentationAnchors'),('PhysicsRig','Bodies15'),('VisualRoot','Bones22'),('VisualRoot','SkinnedMesh72Correctives')],
 'Physics_Body_Anatomy':[(p,n) for n,p,_,_ in body_specs if p],
 'Joint_Space':[('VisualDesired','RemoveBindOffsetK'),('RemoveBindOffsetK','BodyDesired'),('BodyDesired','ParentRelativeRd'),('RestR0','TargetT'),('JointFrameJ','TargetT'),('ParentRelativeRd','TargetT'),('TargetT','ConfigurableJoint')],
 'Physics_Tick_Sequence':[('FeedbackNminus1','ConsumeIntentN'),('ConsumeIntentN','States'),('States','PlanTargets'),('PlanTargets','ComposeAndClamp'),('ComposeAndClamp','SingleWriter'),('SingleWriter','UnityPhysicsN'),('UnityPhysicsN','CollectContactsN'),('CollectContactsN','NextFixedTick')],
 'Presentation_Sequence':[('PhysicalInterpolatedPose','BindWorldMapping'),('BindWorldMapping','ClavicleTailComposition'),('ClavicleTailComposition','FinalizeLocals'),('FinalizeLocals','Correctives72'),('Correctives72','SkinAndSockets'),('SkinAndSockets','Camera')],
 'Parallel_State_Machines':[('GlobalGate','Locomotion'),('GlobalGate','LeftArm'),('GlobalGate','RightArm'),('LeftArm','LeftGrip'),('RightArm','RightGrip'),('Locomotion','PoseResolver'),('LeftArm','PoseResolver'),('RightArm','PoseResolver')],
 'Arm_Action_State_Diagrams':[('Relaxed','PunchWindup'),('PunchWindup','Strike'),('Strike','PunchRecovery'),('PunchRecovery','Relaxed'),('Relaxed','GrabReach'),('GrabReach','GrabHold'),('GrabHold','Lift'),('Lift','Release'),('GrabHold','Release'),('Release','Relaxed'),('AnyState','Disabled')],
 'Grip_Lifecycle':[('None','Candidate'),('Candidate','PendingAuthority'),('PendingAuthority','Attached'),('Attached','Breaking'),('Attached','ReleaseRequested'),('Breaking','CleanupLease'),('ReleaseRequested','CleanupLease'),('CleanupLease','Released'),('Released','None')],
 'Physics_Feedback_Loop':[('PhysX','ContactsAndBodyPose'),('ContactsAndBodyPose','SupportCOM'),('SupportCOM','Balance'),('Balance','BoundedCommands'),('BoundedCommands','PhysX')],
 'Network_Authority':[('ClientIntent','ServerValidation'),('ServerValidation','AuthorityIsland'),('AuthorityIsland','CharactersAndHeldObjects'),('CharactersAndHeldObjects','Snapshots'),('Snapshots','RemoteInterpolation'),('RemoteInterpolation','LocalDeformation')],
 'Legacy_Migration':[('FreezeLegacy','IsolatedR06Candidate'),('IsolatedR06Candidate','PhysicsAndVisualGates'),('PhysicsAndVisualGates','GameplayAdapters'),('GameplayAdapters','CosmeticCatalog'),('CosmeticCatalog','NetworkGates'),('NetworkGates','FactoryCutover'),('FactoryCutover','RollbackLegacy')],
 'Implementation_Roadmap':[(f'Phase{phases[i-1][0]:02}_{phases[i-1][1].replace(" ","_").replace("/","_")}',f'Phase{p:02}_{n.replace(" ","_").replace("/","_")}') for i,(p,n,_,_,_) in enumerate(phases) if i>0]}
for title,edges in graphs.items():
    nodes=list(dict.fromkeys(n for e in edges for n in e))
    ids={n:f'n{i}' for i,n in enumerate(nodes)}
    mmd='flowchart TD\n'+'\n'.join(f'  {ids[n]}["{n}"]' for n in nodes)+'\n'+'\n'.join(f'  {ids[a]} --> {ids[b]}' for a,b in edges)+'\n'
    (D/(title+'.mmd')).write_text(mmd,encoding='utf-8')
    # Vertical topological layers for acyclic graphs; cycle diagrams keep an explicit readable grid.
    incoming={n:0 for n in nodes};rank={n:0 for n in nodes}
    for a,b in edges:incoming[b]+=1
    queue=[n for n in nodes if incoming[n]==0];visited=[]
    while queue:
        n=queue.pop(0);visited.append(n)
        for a,b in edges:
            if a!=n:continue
            rank[b]=max(rank[b],rank[a]+1);incoming[b]-=1
            if incoming[b]==0:queue.append(b)
    if len(visited)==len(nodes):
        layers={r:[n for n in nodes if rank[n]==r] for r in sorted(set(rank.values()))}
        width=max(len(v) for v in layers.values());w=max(1050,width*335+40);h=100+len(layers)*105
        pos={n:((w-len(group)*335)/2+i*335,35+r*105) for r,group in layers.items() for i,n in enumerate(group)}
    else:
        columns=3;w=1050;h=100+math.ceil(len(nodes)/columns)*105
        pos={n:(25+(i%columns)*345,35+(i//columns)*105) for i,n in enumerate(nodes)}
    svg=[f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" role="img"><title>{title}</title><defs><marker id="arrow" markerWidth="8" markerHeight="8" refX="7" refY="3" orient="auto"><path d="M0,0 L0,6 L8,3 z" fill="#7a9db5"/></marker></defs><rect width="100%" height="100%" fill="#101b29"/>']
    for a,b in edges:
        x,y=pos[a];u,v=pos[b]
        svg.append(f'<path d="M{x+150},{y+52} C{x+150},{y+84} {u+150},{v-22} {u+150},{v}" stroke="#7a9db5" opacity=".65" fill="none" marker-end="url(#arrow)"/>')
    for n,(x,y) in pos.items():
        svg.append(f'<rect x="{x}" y="{y}" width="305" height="52" rx="8" fill="#22374c" stroke="#69d7bf"/><text x="{x+152}" y="{y+31}" text-anchor="middle" fill="#eff6ff" font-size="13" font-family="sans-serif">{html.escape(n)}</text>')
    svg.append('</svg>');(D/(title+'.svg')).write_text(''.join(svg),encoding='utf-8')

# Verify source protection on every rebuild, without resetting its checkpoint.
protected=json.loads(read(E/'Protected_Asset_Hashes.json'))
changed=[p for p,h in protected.items() if not (ROOT/p).exists() or digest(ROOT/p)!=h]
(E/'Protection_Verification.json').write_text(json.dumps({'passed':not changed,'changed':changed,'count':len(protected)},indent=2),encoding='utf-8')
spike=json.loads(read(E/'Unity_Architecture_Spike.json'))
tests=spike['tests']; pass_count=sum(t['passed'] for t in tests)
dump('Architecture_Validation_Status',{'design_completeness':'PASS after package consistency checks; see Package_Validation.json',
 'source_evidence':'PASS scoped source lines and prior import evidence; gameplay execution NOT VERIFIED',
 'mathematical_correctness':'PASS inverse/neutral identities in spike' if all(t['mathIdentityErrorDegrees']<.1 for t in tests) else 'FAIL',
 'engineering_spike':{'status':'PASS' if pass_count==len(tests) else 'FAIL','passed':pass_count,'total':len(tests),'scope':'Unity6000.4.2f1 isolated temporary-project PlayMode local scenes; no game assets loaded'},
 'runtime_implementation':'NOT VERIFIED / not implemented','visual_quality':'NOT VERIFIED in new physics architecture; prior R06 conditional limitations retained',
 'offline_review_browser_check':'BLOCKED by browser URL security policy for local file URL; no bypass attempted. Static HTML links/data checks passed; user can open file directly.',
 'gameplay_readiness':'NOT VERIFIED','production_ready':False,'protected_files':len(protected),'protected_files_unchanged':not changed,
 'phase02_blockers':[] if pass_count==len(tests) and not changed else ['Resolve failed evidence or protection checks'],
 'target_status':'PHYSICS-FIRST MASTER ARCHITECTURE READY FOR PHYSICS RIG IMPLEMENTATION' if pass_count==len(tests) and not changed else 'BLOCKED',
 'open_tuning':['collider fits','gains/limits','short ankle stability','clavicle visual gate','grip loop budgets','hardware performance','network transport']},'DERIVED')
write('Joint_Target_Conversion_Test_Plan.md','# Joint conversion test and evidence\n\nReal engine: '+spike['unityVersion']+'. Temporary separate Unity project, entered PlayMode, then simulated isolated local PhysicsScenes only. No R06 mesh/production scene was loaded in this spike. Final JSON contains only fixture evidence. Historical failed JSON retains unused asset fields and temporary-project collision layers, which are not project measurements. Use preserved import evidence/project settings instead.\n\nInitial same-project batch could not start alongside an existing Editor. First isolated EditMode attempt rejected runtime scene creation. First PlayMode test failed all15 cases because the parent Rigidbody pose was not synchronized with its Transform before joint frame capture. The failed data is retained. Corrected initializer sets both poses and synchronizes before joint creation; thresholds were unchanged.\n\nEach case: 300 steps x .02 seconds, spring80/damping3/max200, mass1kg sphere radius.2m, gravity off; these are fixture settings only. Pass requires final angle <.25deg and anchor error <.0001m.\n\n| Case | Angle error deg | Anchor error m | Inverse identity deg | Pass |\n|---|---:|---:|---:|---|\n'+'\n'.join(f"| {t['name']} | {t['finalAngleDegrees']:.9g} | {t['anchorErrorMetres']:.9g} | {t['mathIdentityErrorDegrees']:.9g} | {t['passed']} |" for t in tests)+'\n\nNot covered: full15-body chain, actual R06 collider fit, hard-limit contact behavior, gravity, dynamic parent mass ratios, impacts, networking, aesthetics or gameplay. Phase03 must add those tests rather than extrapolate this simple fixture result. Repro source: Spikes/R06ArchitectureSpike.cs.txt; run only in an isolated temporary project, not the open production scene.')
spikes=OUT/'Spikes';spikes.mkdir(exist_ok=True)
shutil.copy2(ROOT/'Assets/_Project/Scripts/Editor/Characters/R06ArchitectureSpike.cs',spikes/'R06ArchitectureSpike.cs.txt')

# Human documents authored separately are indexed in the offline package.
def inline(text):
    text=html.escape(text)
    text=re.sub(r'`([^`]+)`',r'<code>\1</code>',text)
    text=re.sub(r'\*\*([^*]+)\*\*',r'<strong>\1</strong>',text)
    return re.sub(r'\[([^\]]+)\]\((https://[^)]+)\)',r'<a href="\2">\1</a>',text)
def markdown(text):
    out=[];code=False;table=False;items=False
    for line in text.splitlines():
        if line.startswith('```'):
            if table:out.append('</tbody></table>');table=False
            if items:out.append('</ul>');items=False
            out.append('</code></pre>' if code else '<pre><code>');code=not code;continue
        if code:out.append(html.escape(line)+'\n');continue
        if line.startswith('|'):
            if re.match(r'^\|[\s:|-]+\|$',line):continue
            if not table:out.append('<table><tbody>');table=True
            out.append('<tr>'+''.join('<td>'+inline(c.strip())+'</td>' for c in line.strip('|').split('|'))+'</tr>');continue
        if table:out.append('</tbody></table>');table=False
        if line.startswith('- '):
            if not items:out.append('<ul>');items=True
            out.append('<li>'+inline(line[2:])+'</li>');continue
        if items:out.append('</ul>');items=False
        if line.startswith('#'):
            level=min(len(line)-len(line.lstrip('#')),5);out.append(f'<h{level}>'+inline(line[level:].strip())+f'</h{level}>')
        elif line.strip():out.append('<p>'+inline(line)+'</p>')
    if table:out.append('</tbody></table>')
    if items:out.append('</ul>')
    return ''.join(out)
review=OUT/'PawArena_ActiveRagdoll_Master_Architecture_Review';review.mkdir(exist_ok=True)
reference_dir=OUT/'Reference_Images';reference_dir.mkdir(exist_ok=True)
for reference_name in ['Unity_Front.png','Unity_Side.png','Unity_ThreeQuarter.png']:
    shutil.copy2(PRIOR/reference_name,reference_dir/reference_name)
docs=list(sorted(OUT.glob('*.md')))+list(sorted(A.glob('*.md')))
docs.sort(key=lambda p:(p.name!='Active_Ragdoll_Master_Architecture.md',p.name))
nav=[];sections=[]
for i,p in enumerate(docs):
    title=p.stem.replace('_',' '); rel=p.relative_to(OUT).as_posix()
    nav.append(f'<a href="#doc{i}">{html.escape(title)}</a>')
    sections.append(f'<article id="doc{i}"><a class="file" href="../{rel}">Markdown source</a>'+markdown(read(p))+'</article>')
for name in graphs:
    sections.append(f'<article id="diagram-{name}"><h2>{name.replace("_"," ")}</h2><img loading="lazy" src="../Diagrams/{name}.svg" alt="{name}"/><p><a href="../Diagrams/{name}.mmd">Editable Mermaid</a></p></article>')
    nav.append(f'<a href="#diagram-{name}">Diagram: {name.replace("_"," ")}</a>')
sections.insert(1,'<article id="r06-reference"><h2>R06 locked visual reference</h2><p>Prior integration render, unchanged source. These are not renders of a new Physics Rig or evidence of dynamic visual acceptance.</p>'+''.join(f'<img style="max-width:32%" src="../Reference_Images/{n}" alt="Prior R06 {n}"/>' for n in ['Unity_Front.png','Unity_Side.png','Unity_ThreeQuarter.png'])+'</article>')
nav.insert(1,'<a href="#r06-reference">R06 visual reference</a>')
jsonlinks=''.join(f'<li><a href="../{p.relative_to(OUT).as_posix()}">{p.relative_to(OUT).as_posix()}</a></li>' for p in sorted(OUT.rglob('*.json')))
page='''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Paw Arena — Physics-first master architecture</title>
<style>html{scroll-behavior:smooth}body{margin:0;background:#0d1622;color:#e7edf6;font:16px/1.6 system-ui}aside{position:fixed;top:0;bottom:0;width:270px;overflow:auto;background:#132234;padding:20px}aside a{display:block;font-size:12px;margin:9px 0}main{margin-left:320px;max-width:1100px;padding:28px 40px}a{color:#8ee5cf}h1,h2,h3{line-height:1.25;color:#fff}header{border-bottom:2px solid #66d2b5;padding-bottom:25px}article{padding:24px 0;border-bottom:1px solid #34465c;scroll-margin:12px}p{max-width:100ch}code{background:#23364c;padding:2px 5px;border-radius:4px;font-size:.85em}pre{white-space:pre-wrap;background:#152335;padding:18px;overflow:auto}table{border-collapse:collapse;font-size:13px;display:block;overflow:auto}td{border:1px solid #3a5069;padding:10px;vertical-align:top;min-width:100px}tr:first-child{background:#233b52;font-weight:600}img{max-width:100%;height:auto}.badge{display:inline-block;background:#1d4b40;padding:8px 16px;border-radius:12px;margin:4px}.warn{background:#5b4220}.file{font-size:12px}input{width:95%;padding:10px;background:#0d1622;color:white;border:1px solid #55738e}@media(max-width:900px){aside{position:relative;width:auto;max-height:240px}main{margin:0;padding:20px}td{min-width:130px}}</style>
<aside><h2>Review package</h2><input id="filter" placeholder="Filter sections" aria-label="Filter sections"><nav>'''+''.join(nav)+'''<a href="#data">JSON & evidence</a></nav></aside><main><header><p>PAW ARENA / PHASE 01B + 01C / 2026-12-04</p><h1>Physics-first Active Ragdoll</h1><p>Thiết kế, bằng chứng mã nguồn và kế hoạch chuyển đổi. Không phải bản ragdoll production đã triển khai.</p><span class="badge">15 bodies / 14 structural joints</span><span class="badge">22 visual bones / 72 correctives</span><span class="badge">Joint spike '''+str(pass_count)+'''/15</span><span class="badge warn">Gameplay & visual runtime: NOT VERIFIED</span></header>'''+''.join(sections)+'<article id="data"><h2>JSON & evidence</h2><ul>'+jsonlinks+'</ul></article></main><script>document.getElementById("filter").addEventListener("input",e=>{const q=e.target.value.toLowerCase();document.querySelectorAll("nav a").forEach(a=>a.style.display=a.textContent.toLowerCase().includes(q)?"block":"none")});</script></html>'
(review/'index.html').write_text(page,encoding='utf-8')

required=['Architecture_Module_Inventory','Physics_Ownership_Matrix','Bone_Ownership_Matrix','R06_Physics_Anatomy','Physics_Body_Candidates','Joint_Frame_Contract','Collision_Policy_Matrix','Muscle_Profile_Schema','Action_State_Contract','Arm_Action_Compatibility_Matrix','Configuration_Schema','Runtime_Execution_Contract','Architecture_Decisions','Legacy_Migration_Matrix','Architecture_Risk_Register','Implementation_Dependency_Graph','Phase_Acceptance_Criteria','Architecture_Validation_Status']
checks={'required_json':all((OUT/(n+'.json')).exists() for n in required),'body_count_15':len(body_rows)==15,'joint_count_14':len(frames)==14,
 'mass_sum_one':abs(sum(r['mass_share'] for r in body_rows)-1)<1e-8,'visual_bones22':len(owners)==22,
 'unique_bone_owners':len({o['bone'] for o in owners})==22,'frames_right_handed':all(abs(f['determinant']-1)<1e-6 for f in frames),
 'all_anchors_coincident_at_bind':all(np.linalg.norm(vec(f['world_pivot_m'])-next(vec(r['origin_world_bind_m']) for r in body_rows if r['id']==f['parent'])-vec(f['connected_anchor_local_m']))<1e-7 for f in frames),
 'collision_pairs_complete':len(collisions)==105,'arm_combinations_complete':len(matrix)==81,'editable_diagrams15':len(graphs)==15,
 'adrs14':len(adrs)==14,'protected_unchanged':not changed,'spike15pass':pass_count==15}
checks['unique_body_parent_tree']=len({f['child'] for f in frames})==14 and all(f['parent'] in body_ids and f['child']!=f['parent'] for f in frames)
checks['joint_limits_ordered']=all(f['hard_limit_degrees']['lowX']<=f['hard_limit_degrees']['highX'] and f['hard_limit_degrees']['Y']>=0 and f['hard_limit_degrees']['Z']>=0 for f in frames)
checks['no_slerp_locked_axes']=all(f['drive_mode']!='Slerp' or 'Locked' not in f['angular_motion'] for f in frames)
checks['all_required_human_docs']=all((OUT/(n+'.md')).exists() for n in ['Active_Ragdoll_Master_Architecture','Contract_Index','Physics_Ownership_Contract','Physics_Rig_Design','Joint_Space_Convention','Motion_And_Muscle_Contracts','Actions_Grip_And_Pose_Contract','Deformation_And_Corrective_Contract','Physics_Execution_Order','Data_Lifecycle_Network_Contracts','Legacy_Source_Code_Audit','Legacy_Physics_Audit','Legacy_Migration_Matrix','Legacy_Architecture_Gap_Analysis','Gameplay_Regression_Risk_Register','Skin_Cosmetic_Migration_Plan','Production_Cutover_Plan','Rollback_Plan','Phase02_Construction_Brief','Implementation_Roadmap','Sources_And_Reproduction'])
checks['all_30_master_answers']=all(re.search(r'^'+str(i)+r'\. ',read(OUT/'Active_Ragdoll_Master_Architecture.md'),re.M) for i in range(1,31))
checks['collision_pairs_unique_symmetric']=len({tuple(sorted((p['a'],p['b']))) for p in collisions})==105 and all(p['symmetric'] for p in collisions)
checks['candidate_bind_mapping_reconstructs']=all(np.max(np.abs((np.array(o['derived_bind_offset_K'])+np.pad(next(vec(r['origin_world_bind_m']) for r in body_rows if r['id']==o['physical_owner']).reshape(3,1),((0,1),(3,0))))-np.array(axis_map[o['bone']]['unity_rest_world_matrix'])))<1e-7 for o in owners if o['physical_owner'])
all_json=list(OUT.rglob('*.json'))
for p in all_json:json.loads(read(p))
checks['all_json_parse']=True
links=re.findall(r'(?:href|src)="([^"]+)"',page)
checks['review_local_links_exist']=all((review/url.split('#')[0]).exists() for url in links if not url.startswith(('https:','#')))
dump('Package_Validation',{'checks':checks,'passed':all(checks.values()),'json_count':len(all_json),'diagram_count':len(graphs),'source_scope':'See Legacy_Dependency_Map; regex findings are not semantic execution traces'},'DERIVED')
assert all(checks.values()),checks
zip_path=OUT/'PawArena_ActiveRagdoll_Architecture_Essential_Review.zip'
files=[p for p in OUT.rglob('*') if p.is_file() and p.suffix.lower()!='.zip']
with zipfile.ZipFile(zip_path,'w',zipfile.ZIP_DEFLATED,compresslevel=7) as archive:
    for p in files:archive.write(p,p.relative_to(OUT))
with zipfile.ZipFile(zip_path) as archive:assert archive.testzip() is None
assert zip_path.stat().st_size<25*1024*1024
print(json.dumps({'checks':checks,'files':len(files),'zip_bytes':zip_path.stat().st_size,'html':str(review/'index.html')},indent=2))
