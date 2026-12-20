import bpy, numpy as np, sys, math, struct
from math import sin,cos,pi,sqrt
from mathutils import Matrix,Vector
from pathlib import Path
d=Path('UserSettings/FurR06').resolve()
o=next(o for o in bpy.context.scene.objects if o.type=='MESH')
me=o.data
s=bpy.context.scene
s.render.engine='CYCLES'
s.cycles.samples=7;s.cycles.use_denoising=True;s.cycles.max_bounces=3
s.render.resolution_percentage=100;s.render.resolution_x=384;s.render.resolution_y=384
s.render.image_settings.file_format='PNG';s.render.image_settings.color_mode='RGBA';s.render.film_transparent=True
s.render.use_compositing=False;s.render.use_sequencer=False
s.render.threads_mode='FIXED';s.render.threads=8
s.world=bpy.data.worlds.new('Studio')
s.world.use_nodes=True
bg=next(n for n in s.world.node_tree.nodes if n.type=='BACKGROUND')
bg.inputs[0].default_value=(.76,.83,1,1);bg.inputs[1].default_value=.68
c=bpy.data.cameras.new('Ref');c.type='ORTHO';c.ortho_scale=4.76
cam=bpy.data.objects.new('Cam',c);s.collection.objects.link(cam);s.camera=cam
target=Vector((0,0,2.17))
def point(ob,offset,center=target):
 ob.location=center+Vector(offset);ob.rotation_euler=(-Vector(offset)).to_track_quat('-Z','Y').to_euler()
lights=[]
for pos,power,size in [((-3.8,-5,5),540,5),((4,-3,2),220,4),((1,3.2,4),560,3.7)]:
 ld=bpy.data.lights.new('Softbox','AREA');ld.energy=power;ld.shape='DISK';ld.size=size
 l=bpy.data.objects.new('Softbox',ld);s.collection.objects.link(l);lights.append((l,pos))

def material(name):
 m=bpy.data.materials.new(name)
 m.use_nodes=True
 bs=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 return m,bs
mat,bs=material('Coat')
me.materials[0]=mat
node=mat.node_tree.nodes.new('ShaderNodeTexImage')
mat.node_tree.links.new(node.outputs[0],bs.inputs['Base Color'])
emit=mat.node_tree.nodes.new('ShaderNodeTexImage')
mat.node_tree.links.new(emit.outputs[0],bs.inputs['Emission Color'])
def render(name,back):
 node.image=bpy.data.images.load(str(d/'Bake'/(name+'.png')),check_existing=True)
 glow=d/'Bake'/(name+'_light.png')
 emit.image=bpy.data.images.load(str(glow),check_existing=True) if glow.exists() else None
 bs.inputs['Emission Strength'].default_value=.53 if glow.exists() else 0
 bs.inputs['Metallic'].default_value=.46 if name=='gold' else 0
 gloss={'gold':.61,'crystal':.46,'geode':.43,'porcelain':.39,'hologram':.34}.get(name,.25)
 bs.inputs['Roughness'].default_value=1-gloss
 for angle in ([0,174] if back else [0]):
  rot=Matrix.Rotation(math.radians(angle),3,'Z')
  point(cam,rot@Vector((0,-10,0)),target)
  for l,pos in lights:point(l,rot@Vector(pos))
  s.render.filepath=str(d/'Icons'/(name+('_back' if angle else '')+'.png'))
  assert bpy.ops.render.render(write_still=True)=={'FINISHED'}
 for n in (node,emit):
  if n.image:bpy.data.images.remove(n.image)
names=[x.split()[0] for x in (d/'Skins.txt').read_text().splitlines() if x.strip()]
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
# Low-poly ornaments. One shared swatch texture, one skinned draw per cat.
parts=[]
mats={}
gold='FFBB44';ivory='FFF1C8';red='D51A37';ink='221735';blue='42E5FF'
def part(verts,faces,color,bone,fx=0,flat=False):
 if color not in mats:
  m,b=material(color)
  rgb=tuple((int(color[i:i+2],16)/255)**2.2 for i in (0,2,4))
  b.inputs['Base Color'].default_value=rgb+(1,)
  b.inputs['Roughness'].default_value=.34
  if color==gold:b.inputs['Metallic'].default_value=.45
  mats[color]=m
 mesh=bpy.data.meshes.new('Trim')
 mesh.from_pydata(verts,[],faces)
 mesh.update()
 mesh.materials.append(mats[color])
 for f in mesh.polygons:f.use_smooth=not flat
 ob=bpy.data.objects.new('Trim',mesh)
 s.collection.objects.link(ob)
 parts.append((ob,bone,fx,color))
def ball(pos,size,color,bone='Chest',fx=0,tilt=0,n=12):
 R=Matrix.Rotation(tilt,3,'Y')
 v=[Vector(pos)+R@Vector((0,0,size[2]))];f=[]
 h=n//2
 for j in range(1,h):
  t=pi*j/h
  for i in range(n):
   a=i*2*pi/n
   v.append(Vector(pos)+R@Vector((size[0]*sin(t)*cos(a),size[1]*sin(t)*sin(a),size[2]*cos(t))))
 v.append(Vector(pos)+R@Vector((0,0,-size[2])))
 for i in range(n):
  k=(i+1)%n
  f.append((0,1+i,1+k))
  for j in range(h-2):
   a=1+j*n
   f.append((a+i,a+i+n,a+k+n,a+k))
  a=1+(h-2)*n
  f.append((a+k,a+i,len(v)-1))
 part(v,f,color,bone,fx)
def tube(path,radii,color,bone='Chest',fx=0,n=9,flat=False):
 v=[];f=[];path=list(map(Vector,path))
 if len(path) in [6,7,8] and not flat:
  path=[q for a,b in zip(path,path[1:]) for q in (a.lerp(b,.16),a.lerp(b,.84))]
  radii=[q for a,b in zip(radii,radii[1:]) for q in (.84*a+.16*b,.16*a+.84*b)]
 side=Vector((0,1,0))
 for i,p in enumerate(path):
  t=(path[min(len(path)-1,i+1)]-path[max(0,i-1)]).normalized()
  if abs(side.dot(t))>.98:side=Vector((1,0,0))
  right=t.cross(side).normalized();side=right.cross(t).normalized()
  for j in range(n):
   a=2*pi*j/n
   v.append(p+radii[i]*(side*cos(a)+right*sin(a)))
   if i:
    a=(i-1)*n+j;b=(i-1)*n+(j+1)%n
    f.append((a,b,b+n,a+n))
 if (path[0]-path[-1]).length<.00001:
  v=v[:-n]
  f=[tuple(x%len(v) for x in face) for face in f]
 else:f.extend([tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))])
 part(v,f,color,bone,fx,flat)
def ring(pos,rx,rz,width,col,bone='Chest',tilt=0,fx=0):
 r=Matrix.Rotation(tilt,3,'Y')
 tube([Vector(pos)+r@Vector((rx*cos(i*pi/20),0,rz*sin(i*pi/20))) for i in range(41)],[width]*41,col,bone,fx,7)
def crystal(x,y,z,dx,length,r,col,bone='Chest'):
 tube([(x,y,z),(x+.18*dx,y,z+.16*length),(x+.73*dx,y+.036,z+.74*length),(x+dx,y+.03,z+length)],[r*.7,r,r*.72,.004],col,bone,n=6,flat=True)
def star(pos,rad,col,bone='Chest',fx=0):
 x,y,z=pos
 for a in (0,pi/2):ball(pos,(rad*.19,rad*.22,rad),col,bone,fx,a,8)

# Guided lofts for curved cheek fur, bevelled costume pieces, feathering and ribbons.
def plume(path,radii,col,bone,fx=0,depth=.55,n=9):
 pts=[Vector(p) for p in path]
 v=[];faces=[]
 for i,p in enumerate(pts):
  tan=(pts[min(i+1,len(pts)-1)]-pts[max(0,i-1)]).normalized()
  side=tan.cross(Vector((0,1,0))).normalized()
  normal=side.cross(tan).normalized()
  for j in range(n):
   t=j*2*pi/n
   v.append(p+radii[i]*(depth*cos(t)*normal+sin(t)*side))
   if i:
    k=(i-1)*n+j;l=(i-1)*n+(j+1)%n
    faces.append((k,l,l+n,k+n))
 faces.extend([tuple(reversed(range(n))),tuple(range(len(v)-n,len(v)))])
 part(v,faces,col,bone,fx)
def petal(origin,end,r,col,bone,fx=0,bow=0,depth=.51):
 a=Vector(origin);b=Vector(end)
 s=(b-a).cross(Vector((0,1,0))).normalized()
 plume([a.lerp(b,t)+s*bow*sin(pi*t) for t in (0,.21,.47,.72,.91,1)],[r*.35,r*.87,r,r*.68,r*.25,.006],col,bone,fx,depth)
def bead(pos,r,col,bone,fx=0,n=8):ball(pos,(r,r,r),col,bone,fx,0,n)
def loop(z,rx,ry,r,col,bone='Chest',dip=0):
 tube([(rx*cos(i*pi/16),ry*sin(i*pi/16),z+dip*sin(i*pi/16)) for i in range(33)],[r]*33,col,bone,n=8)
def ridge(pos,rx,rz,col,bone,tilt=0,fx=0):
 x,y,z=pos
 a=Matrix.Rotation(tilt,3,'Y')
 v=[Vector(pos)+a@Vector((0,sign*.052,0)) for sign in [-1,1]]
 v.extend(Vector(pos)+a@Vector((rx*sin(i*pi/2),0,rz*cos(i*pi/2))) for i in range(4))
 part(v,[(0,2+(i+1)%4,2+i) for i in range(4)]+[(1,2+i,2+(i+1)%4) for i in range(4)],col,bone,fx,True)
def spiral(o,r,color,bone,sgn=1):
 x,y,z=o
 tube([(x+sgn*r*(1-i/21)*cos(i*.36),y,z+r*(1-i/21)*sin(i*.36)) for i in range(19)],[.028-i*.0009 for i in range(19)],color,bone,n=6)
def jewel(pos,r,color,bone='Chest',outside=gold):
 x,y,z=pos
 ring(pos,r,r*1.04,r*.18,outside,bone)
 ball((x,y+(.02 if y>0 else -.02),z),(r*.92,r*.51,r*.97),color,bone,n=10)
def bow(z,col,trim):
 for j in (-1,1):
  ball((.169*j,-.57,z+.04),(.189,.097,.14),col,'Chest',tilt=-.32*j)
  petal((0,-.621,z),(.212*j,-.698,z-.325),.076,col,'Chest')
 bead((0,-.685,z),.09,trim,'Chest')
def features(idx,A,B,C,D):
 h='Head';c='Chest'
 light='FFF9E4'
 eyes=[gold,'53CEFE','76EFC1','729DFF','A7E4BE','61D2F3','B6E487','FC9536','9CFFD6','A899EE',gold,'F8B563','FE657F','D8FB53']
 iris=eyes[idx] if idx<14 else (['FFAD39','76C7FE','FFC12A','46F1D3','ED863D','69FFDF','F22F61','FCE435','3595E8','FF46E8','EA8CFF','FF3456','8E70FF','C3FF43','43F2EF','FFF396','AF86FF','E585FF','FF6C19','39D9F7','42E5FF','FFAE52','FF6924','FF3842','FFC550','ADFF4D'][idx-14])
 for j in (-1,1):
  # The domed eye inlay sits on the head. The original face slots remain intact.
  for off,z,rx,rz,dep,col in [(-.597,3.552,.148,.214,.099,'201A2D'),(-.621,3.54,.131,.185,.094,iris),(-.668,3.583,.098,.143,.074,'11162A')]:
   ball((j*.256,off,z),(rx,dep,rz),col,h,n=14)
  bead((j*.256-.039,-.737,3.635),.043,'FFFFFF',h,n=10)
  bead((j*.256+.049,-.72,3.501),.018,light,h)
  if idx in (16,19,24,33,35,36,37,38,39) or idx<16:
   col=(C if idx in (0,1,4,14,33,35) else A)
   if idx==5:col=B if j==1 else C
   if idx in (36,37):col='2B172A'
   for i in range(2):
    petal((j*.50,-.12,3.341-i*.125),(j*(.859-.072*i),-.155,3.38-i*.197),.107-i*.007,col,h,bow=-j*.035,depth=.89)
  if idx<16 or idx in (33,35):
   petal((j*.38,-.184,3.96),(j*.55,-.075,4.27),.076,'FFB1A3' if idx!=33 else '6AADE3',h,depth=.31)
 if idx not in (16,18,19,20,22,23,25,26,27,28,29,30,31,32,34,35,36,37,38,39):
  for i in (-1,0,1):
   end=(.128*i+.094,.018,4.203-.068*abs(i))
   petal((.117*i,-.084,3.936),end,.109,A if i<=0 else (C if idx==5 else A),h,bow=.052)
def common(idx,A,B,C,D):
 c='Chest';h='Head'
 # Tuft lengths and collar cut vary with the coat.
 if idx in (0,1,2,3,5,6,13,14,15):
  fld=C if idx not in (2,5,15) else (A if idx!=2 else '504867')
  for j in [-1,1,0]:
   petal((j*.153,-.446,2.827),(.385*j,-.694+.085*abs(j),2.32+.182*abs(j)),.161,fld,c,bow=.047*j,depth=.79)
  for j in [-1,1]:
   petal((.04*j,.39,2.85),(.35*j,.55,2.528),.13,A,c,bow=.078*j,depth=.7)
 if idx==0:
  loop(2.75,.556,.487,.043,'357D83');bead((0,-.626,2.61),.099,gold,c)
 if idx==1:
  loop(2.752,.57,.501,.047,'304872');ridge((0,-.61,2.615),.102,.125,'B9E4F7',c)
 if idx==2:
  loop(2.74,.564,.52,.066,'962744');jewel((0,-.605,2.669),.101,red)
 if idx==3:
  for j in [-1,1]:petal((.42*j,.057,3.919),(.75*j,.07,4.15),.118,'FCF6F3',h)
 if idx==4:bow(2.634,'D73A59',gold)
 if idx==5:
  loop(2.746,.57,.516,.053,'438F98');bead((0,-.62,2.595),.12,gold,c)
  tube([(-.069,-.717,2.60),(0,-.746,2.567),(.069,-.717,2.60)],[.011,.015,.011],ink,c,n=6)
 if idx==6:
  loop(2.736,.57,.52,.048,B);star((0,-.641,2.55),.124,'D5EAFF')
 if idx==7:
  for j in [-1,1]:
   petal((j*.03,-.575,2.617),(j*.45,-.577,2.452),.122,B,c,bow=j*.07)
  ball((0,-.62,2.604),(.159,.089,.17),A)
  for j in [-1,1]:tube([(j*.586,.12,2.675),(j*.746,.15,2.918),(j*.824,.13,2.668)],[.157,.072,.04],C)
 if idx==8:
  for j in [-1,1]:
   tube([(.156*j,0,3.94),(.223*j,.02,4.22),(.31*j,.02,4.345)],[.045,.024,.031],B,h)
   bead((.31*j,.02,4.345),.079,D,h)
  for j in [-1,1,0]:bead((.136*j,.558,2.58-.115*abs(j)),.058,D,c)
 if idx==9:
  for j in [-1,1]:
   for i,col in enumerate(['FF8EAA','FFF293','68DFDE']):
    petal((.24*j,.39,2.699-i*.095),(.74*j,.369,2.95-i*.182),.088,col,c,bow=-j*.065)
  star((0,-.587,2.616),.179,gold)
 if idx==10:
  for j in [-1,1]:
   for i in range(3):petal((j*(.44+.013*i),.163,2.65-.03*i),(j*(.64+i*.142),.21,3.04-i*.154),.072,C,c)
  bow(2.626,'7D4429','FFBE4B')
 if idx==11:
  for i in range(12):
   a=pi*i/6
   petal((.448*cos(a),.403*sin(a),2.821),(.84*cos(a),.693*sin(a),2.512),.19,A if i%2 else C,c,depth=.8)
 if idx==12:bow(2.631,B,ivory)
 if idx==13:
  for j in [-1,1]:petal((.2*j,.44,2.671),(.56*j,.52,2.853),.113,D,c,bow=.04*j)

def rare(i,A,B,C,D):
 h='Head';c='Chest'
 if i==14:
  for j in [-1,1]:
   for k in range(3):
    petal((.502*j,-.126,3.45-.14*k),((.931-.067*k)*j,-.2,3.47-.263*k),.146,C if k!=1 else B,h,bow=-j*.06,depth=.69)
   petal((.18*j,.371,2.68),(.643*j,.478,2.906),.137,B,c,depth=.73)
 if i==15:
  loop(2.706,.614,.558,.083,'3481A1')
  loop(2.636,.635,.56,.024,gold)
  jewel((0,-.636,2.55),.129,D)
  ring((.533,-.11,4.012),.086,.123,.024,gold,h,.46)
 if i==16:
  for k in range(8):
   a=k*pi/4
   ball((.202*cos(a),.192*sin(a),4.06),(.159,.154,.164),'F97720' if k%2 else 'FF9734',h,n=10)
  tube([(0,0,4.14),(0,0,4.31),(.123,0,4.40)],[.087,.064,.039],'593C2C',h)
  for j in [-1,1]:petal((0,-.155,4.21),(j*.326,-.208,4.26),.082,'8CC83B',h,bow=-.065*j)
  for k in range(10):
   a=k*pi/5
   petal((.406*cos(a),.403*sin(a),2.86),(.818*cos(a),.716*sin(a),2.431),.182,'578F36' if k%2 else 'A1C431',c)
 if i==17:
  for k in range(3):
   loop(2.671+k*.086,.651-k*.045,.589-k*.026,.069,[C,A,C][k],c,.116 if k%2 else -.076)
  for j in [-1,1]:
   petal((.35*j,.446,2.7),(.686*j,.75,1.64),.129,C,c,bow=-j*.185)
  ridge((0,-.63,2.67),.125,.19,gold,c)
  ridge((0,-.685,2.67),.073,.113,'33DCCB',c)
 if i==18:
  loop(2.716,.642,.578,.088,B)
  loop(2.671,.668,.646,.027,A)
  for j in [-1,1]:
   ball((j*.441,-.432,3.29),(.156,.121,.149),B,h)
   for k,col in enumerate([A,B,D]):ball((j*.441,-.526-.03*k,3.29),(.136-.038*k,.045,.136-.038*k),col,h)
   ball((j*.269,.563,2.16),(.241,.246,.564),B,c)
   for z in [1.89,2.41]:ball((j*.269,.579,z),(.245,.258,.064),A,c)
 if i==19:
  tube([(-.02,0,4.02),(-.015,0,4.19),(-.15,.012,4.39),(-.341,-.023,4.51),(-.518,-.03,4.426)],[.386,.298,.209,.119,.01],A,h,n=16)
  ball((-.05,0,4.059),(.689,.534,.08),B,h,n=20)
  ball((-.05,0,4.122),(.465,.381,.063),gold,h,n=18)
  star((-.06,-.369,4.18),.106,D,h)
  loop(2.718,.59,.546,.058,gold)
  ball((0,-.649,2.403),(.172,.149,.18),D)
  ball((0,-.655,2.58),(.084,.082,.107),gold)
 if i==20:
  for j in [-1,1]:
   plume([(.113*j,.012,2.664),(.53*j,.05,2.79),(.861*j,.087,3.066),(.975*j,.13,3.399)],[.122,.219,.175,.008],B,c)
   petal((.299*j,-.148,2.64),(.91*j,-.006,3.197),.139,D,c,bow=.081*j)
   crystal(j*.12,-.646,3.258,j*.032,-.125,.035,ivory,h)
  bow(2.619,'BB2347',gold)
  jewel((0,.618,2.538),.159,D)
 if i==21:
  for j in [-1,1]:
   ball((j*.588,-.046,3.613),(.194,.201,.236),'1E3881',h)
   ridge((j*.711,-.206,3.683),.101,.261,C,h,j*.46)
   tube([(j*.52,.32,2.481),(j*.978,.45,2.902),(j*.708,.451,2.895),(j*1.013,.466,3.265)],[.121,.088,.082,.009],C,c,n=5,flat=True)
 if i==22:
  for j in [-1,1]:
   for k in range(5):
    a=k*2*pi/5
    petal((.395*j,-.41,3.923),(.395*j+.18*cos(a),-.432,3.923+.18*sin(a)),.064,'336AB8',h)
   bead((.395*j,-.465,3.923),.058,gold,h)
  loop(2.698,.595,.537,.056,B)
  loop(2.635,.637,.574,.022,gold)
  jewel((0,.606,2.503),.145,'3276C0')
 if i==23:
  for j in [-1,1]:
   for k in range(4):
    x=j*(.57+.117*k)
    tube([(x-.105,.34,2.51+k*.13),(x+.104,.34,2.51+k*.13)],[.085,.085],D if k%2 else B,c,n=4,flat=True)
   tube([(.378*j,-.461,3.692),(.692*j,-.293,3.694)],[.044,.047],D if j>0 else B,h,n=4,flat=True)
 if i==24:
  for j in [-1,1]:
   petal((.44*j,.16,2.628),(.936*j,.231,3.378),.199,A,c,bow=.16*j)
   petal((.47*j,.04,2.55),(.886*j,.14,3.246),.091,C,c,bow=.162*j)
   plume([(.15*j,.56,2.497),(.52*j,.58,2.355),(.879*j,.61,1.91),(.585*j,.592,1.339),(.869*j,.544,1.23)],[.097,.212,.132,.087,.006],C,c)
  jewel((0,-.628,2.435),.169,D,c,B)

def epic(i,A,B,C,D):
 c='Chest';h='Head'
 if i==25:
  for j in [-1,1]:
   for k in range(3):
    tube([(j*.274,.55,2.387),(j*(.86+.089*k),.625,2.937-.301*k),(j*(1.11+.087*k),.523,2.69-.521*k)],[.096,.077,.009],B,c,n=7)
    bead((j*(.86+.089*k),.618,2.937-.301*k),.079,C,c)
  ball((0,.645,2.326),(.321,.158,.392),B)
  ridge((0,.825,2.4),.155,.223,C,c)
  for j in [-1,1]:bead((.144*j,-.536,3.87),.069,C,h)
 if i==26:
  for j in [-1,1]:
   ball((.667*j,.03,3.547),(.141,.26,.29),B,h)
   ball((.75*j,-.048,3.561),(.087,.226,.192),D,h)
   ring((.414*j,.574,2.431),.335,.335,.035,C,c)
  loop(2.712,.636,.589,.048,D)
  ridge((0,-.631,2.421),.156,.227,B,c)
 if i==27:
  for j in [-1,1]:
   for k in range(3):
    x=.53+.13*k
    tube([(x*j,0,3.426),((x+.14)*j,0,3.426)],[.134 if k!=1 else .083]*2,'B0BBC8' if k!=1 else B,h,n=7,flat=True)
  for k in [-1,0,1]:
   petal((.138*k,-.094,3.946),(.138*k+.19,-.019,4.246-.044*abs(k)),.121,B,h)
  loop(2.72,.629,.571,.097,B)
  for j in [-1,1]:bead((.242*j,-.582,2.71),.074,D,c)
 if i==28:
  loop(2.694,.593,.55,.076,C)
  for j in [-1,1]:
   tube([(j*.54,.523,2.692),(-j*.532,.584,1.956)],[.089,.092],C,c)
   for k in [-1,1]:
    bead((.54*j,.534,2.694+.063*k),.093,C,c)
  ball((0,.673,2.501),(.322,.161,.259),C)
  for j in [-1,1]:ball((.131*j,.826,2.497),(.086,.047,.093),B)
 if i==29:
  for j in [-1,1]:
   for k in range(4):
    petal((j*(.157+.024*k),.425+.028*k,2.385-.062*k),((1.031-.083*k)*j,.618,3.02-.28*k),.127,[gold,C,A,C][k],c,bow=.159*j)
   ring((.586*j,-.105,4.065),.097,.139,.03,C,h,.22*j)
  jewel((0,.713,2.509),.192,C)
  loop(2.723,.62,.539,.062,gold)
  star((0,-.659,2.498),.23,C)
 if i==30:
  for j in [-1,1]:
   for k in range(4):
    crystal((.222+.13*k)*j,.421,2.342,j*(.198+.11*k),.931-.135*k,.176,[B,D,A,C][k])
   crystal(.459*j,-.265,3.925,.198*j,.48,.122,A,h)
  ridge((0,-.636,2.359),.204,.265,B,c)
  ridge((0,-.706,2.372),.131,.179,C,c)
 if i==31:
  for j in [-1,1]:
   ring((.363*j,.538+.024*j,2.384),.639,.318,.048,D if j>0 else C,c,.726*j)
   bead((j*.84,.536,1.968),.105,D,c)
  ball((0,.663,2.507),(.236,.184,.255),C)
  loop(2.711,.61,.55,.053,D)
  jewel((0,-.623,2.5),.137,D,c,B)
 if i==32:
  for j in [-1,1]:
   for k in range(3):
    x=j*(.31+.139*k)
    plume([(x,.382,2.28),(x+.244*j,.45,2.49),(x+.1*j,.431,2.772),(x+.43*j,.473,3.229-.143*k)],[.061,.204,.115,.005],[B,C,D][k],c,depth=.8)
   petal((.4*j,.08,3.96),(.741*j,.036,4.502),.124,C,h,bow=-j*.094)
  jewel((0,-.675,2.39),.173,D,c,C)


def hero(idx,A,B,C,D):
 name=names[idx]
 start=len(parts)
 c='Chest';h='Head';pel='Hips'
 sides=(-1,1)
 if name=='snow_leopard':
  loop(2.69,.66,.57,.109,'326599')
  for j in sides:
   for k in range(2):
    for i in range(5):
     u=i/4
     pt=(j*(.055+.42*u),k-.50,2.75)
     end=(j*(.14+.87*u), (k-.5)*(1.45-.71*u*u),2.11+.69*u)
     petal(pt,end,.204-.06*u,'9CCDEB',c,bow=.095*j,depth=.84)
     petal((j*(.09+.46*u),k-.50,2.81),(end[0]*.96,end[1]*1.12,end[2]+.105),.194-.073*u,'F7FCFF' if i%2 else 'DFEFFF',c,bow=.081*j,depth=.72)
   for i in range(3):
    crystal(j*(.54+i*.117),.01,2.58,j*(.15+i*.07),.56-i*.118,.091,('83E7FF','2DB6FE','9CFCFF')[i])
   for i in range(6):
    a=i*pi/3
    ridge((.205*sin(a),j*.847,2.51+.205*cos(a)),.065,.165,'39BBEF',c,a)
    bead((.324*sin(a),j*.85,2.51+.324*cos(a)),.042,'D3FFFF',c)
   jewel((0,j*.873,2.51),.124,'36BFFF',c,'3766BE')
   star((0,j*.949,2.51),.085,ivory)
 elif name=='geode':
  for j in sides:
   for i in range(5):
    crystal(j*(.39+i*.115),.04 if i%2 else -.11,2.418-i*.025,j*(.115+i*.086),(.64,.81,.69,.75,.459)[i],.164,('7821D3','CB83FF','9946ED')[i%3])
    crystal(j*(.385+i*.122),-.281,2.391-i*.022,j*(.06+i*.062),(.26,.395,.49,.32,.24)[i],.094,('A999FF','5B33B1','67EDFF')[i%3])
   for i in range(4):
    ridge((j*(.15+.137*i),-.583+.053*i,2.44+.072*i),.1,.197,'B977FF',c,-j*.65)
  ridge((0,-.616,2.398),.215,.317,'45216F',c)
  ridge((0,-.678,2.398),.173,.272,'63F8FF',c)
  ridge((0,-.744,2.398),.084,.161,'FBFFFF',c)
  ball((0,.555,2.16),(.546,.19,.557),'281644')
  ring((0,.628,2.17),.488,.48,.068,'7430B6')
  for i in range(16):
   t=i*pi/8
   ridge((.5*sin(t),.719,2.17+.5*cos(t)),.115,.164,'A559F2' if i%2 else '693AB6',c,t)
  for j in range(5):
   crystal(.134*(j-2),.775,1.88,.054*(j-2),.648-abs(j-2)*.143,.111,blue if j%2==0 else '108BBC')
  for j in sides:star((.233*j,.873,2.245+j*.106),.108,ivory)
  crystal(0,1.17,2.04,.085,.495,.209,'AF53FF','Tail_03')
 elif name=='death_moth':
  for j in sides:
   tube([(.24*j,-.19,3.93),(.39*j,-.15,4.23),(.69*j,-.13,4.55),(.84*j,-.1,4.38)],[.043,.036,.055,.015],'FFAE48',h)
   for i in range(4):
    petal(((.33+.02*i)*j,-.15,4.17+.026*i),((.44+.115*i)*j,-.12,4.56-.03*i),.053,'F37B27',h)
    petal((j*(.089+i*.124),-.50+.055*i,2.77),(j*(.043+i*.231),-.729+.084*i,2.156+.172*i),.176,ivory,c,bow=.054*j,depth=.8)
   # Two pairs of curved wings, amber bands and ocelli.
   for k in range(2):
    for m,col in enumerate(['30142E','F5C273','5F2330','CB5019','F69224']):
     y=.51+.15*k+.027*m
     if k:
      path=[((.069+.017*m)*j,y,2.32+.022*m),(.41*j,y,2.58),(.84*j,y,2.81),(1.16*j,y,2.989),((1.42-.012*m)*j,y,3.25-.015*m)]
     else:
      path=[((.095+.017*m)*j,y,2.45-.022*m),(.45*j,y,2.08),(.657*j,y,1.67),(.738*j,y,1.31),((1.03-.015*m)*j,y,.94+.02*m)]
     plume(path,[v*(1-m*.168) for v in [.117,.39,.458,.244,.009]],col,c,depth=.24,n=14)
   for a in range(4):
    pos=(j*(.836+.018*a),.827+.025*a,2.759+.017*a)
    ball(pos,(.304-a*.077,.042,.279-a*.068),('57202A','FFCA58','311C39','FFF4B1')[a],c,tilt=-j*.59,n=16)
   for a in range(3):
    ball((j*.664,.677+.037*a,1.688),(.211-a*.072,.034,.255-a*.079),('57202A','FFBA28','542138')[a])
   for i in range(5):
    bead((j*(.563+.126*i),.797,2.861+.047*i),.037,ivory,c)
    bead((j*(.74+.037*i),.648,1.298+.131*i),.044,ivory,c)
  jewel((0,-.774,2.5),.139,'FF900D',c,'3B1424')
 elif name=='oni_ronin':
  tube([(-.63,-.31,4.41),(-.48,-.48,4.10),(-.24,-.53,3.985),(0,-.56,3.96),(.24,-.53,3.985),(.48,-.48,4.10),(.63,-.31,4.41)],[.01,.086,.126,.134,.126,.086,.01],gold,h)
  for j in sides:
   for i in range(3):
    ball((j*(.73+i*.134),0,2.678-.10*i),(.30,.414,.12),[gold,red,'7B1236'][i],('Left' if j>0 else 'Right')+'UpperArm',0,j*.43)
   tube([(j*.51,-.37,2.74),(.267*j,-.552,2.59),(0,-.652,2.43)],[.07,.07,.061],ivory)
   arm=('Left' if j>0 else 'Right')+'UpperArm'
   for k in range(3):
    for side in sides:
     for i in range(3):
      bead((j*(.61+.128*i+.135*k),side*(.394-.012*i+.009*k),2.713-.104*k-.053*i),.039,gold,arm)
   petal((j*.111,-.57,3.963),(j*.893,-.482,4.245),.103,red,h,bow=.08*j)
   tube([(j*.32,.39,2.16),(j*.641,.47,2.019),(j*.693,.454,1.731)],[.035,.035,.031],gold)
   petal((j*.69,.47,1.81),(j*.736,.443,1.28),.097,red,c)
  ridge((0,-.634,3.949),.159,.21,gold,h)
  ridge((0,-.692,3.949),.093,.131,red,h)
  jewel((0,-.697,2.39),.129,red)
  ball((0,.604,2.13),(.604,.20,.604),'8C1432',c,n=20)
  ring((0,.757,2.13),.523,.523,.065,gold)
  ring((0,.795,2.13),.437,.437,.018,'FFA445')
  for i in range(3):
   a=i*2*pi/3
   ball((.24*cos(a),.806,2.13+.24*sin(a)),(.132,.04,.205),ink,c,0,.55-a)
   for k in range(4):
    t=a+k*pi/6
    ball((.535*cos(t),.826,2.13+.535*sin(t)),(.046,.04,.046),ivory,c,n=8)
 elif name=='ninja':
  for i in range(2):ball((0,0,2.712+i*.125),(.73,.63,.189),[red,'FF3745'][i],c,n=20)
  ball((.40,-.44,3.967),(.286,.16,.254),ivory,h,0,.32,16)
  for j in sides:
   crystal(.40+.165*j,-.444,4.027,.08*j,.267,.122,ivory,h)
   ball((.394+.122*j,-.592,3.97),(.076,.027,.032),red,h,0,-j*.35)
  star((0,.637,2.29),.25,gold)
  for j in sides:
   petal((.4+.13*j,-.552,4.048),(.4+.21*j,-.469,4.274),.066,red,h)
   tube([(.403+.091*j,-.602,3.885),(.4+.171*j,-.587,3.917),(.4+.19*j,-.565,3.963)],[.013,.023,.009],red,h)
   petal((.066*j,-.56,2.748),(.63*j,-.471,2.134),.137,red,c,bow=.114*j)
  ridge((.398,-.613,4.098),.047,.092,red,h)
  bead((.399,-.612,3.863),.033,ink,h)
  jewel((0,-.669,2.632),.138,ink)
  star((0,-.751,2.632),.094,gold)
  loop(2.695,.721,.62,.024,gold)
  for k in [-2,-1,1,2]:
   j=1 if k>0 else -1
   high=abs(k)==1
   fx=1 if high else 2
   path=[(0,.68,1.06),(.46,.81,1.26),(.93,.88,1.55),(1.29,.85,1.98),(1.36,.8,2.389),(1.125,.76,2.958)] if high else [(0,.68,1.06),(.44,.86,1.02),(.82,.9,.89),(1.15,.92,.79),(1.43,.91,.95),(1.56,.85,1.407)]
   path=[(x*j,y,z) for x,y,z in path]
   plume(path,[.084,.194,.258,.289,.228,.008],ink,pel,fx,.91,14)
   petal(path[2],((1.59 if high else 1.64)*j,.818,2.237 if high else 1.05),.178,'43203E',pel,fx,-.16*j,.9)
   for sign in (-1,1):
    petal((path[3][0]+.035*j*sign,path[3][1]+.068*sign,path[3][2]),((1.397 if high else 1.548)*j,.84+.109*sign,2.646 if high else 1.238),.195,'FC343B',pel,fx,-.127*j,.92)
   petal(path[4],path[5],.156,ivory,pel,fx,-.082*j,.95)
   petal(path[3],((1.16 if high else 1.24)*j,1.006,2.444 if high else 1.107),.108,'FFAC43',pel,fx,-.115*j)
 elif name=='galaxy_emperor':
  ball((0,.84,2.67),(.661,.626,.66),'532494',c,n=24)
  ring((0,.84,2.66),.575,.56,.089,'9F4FE4',c,.49)
  for i in range(4):
   a=.55+i*.53
   tube([(.662*sin(a)*cos(k*pi/24),.84+.669*sin(a)*sin(k*pi/24),2.67+.661*cos(a)+.107*sin(k*pi/24*3+a)) for k in range(49)],[.018]*49,'9853DA')
  for i in range(11):
   a=2*pi*i/11
   star((.474*sin(a),1.314,2.669+.464*cos(a)),.067 if i%2 else .108,ivory if i%2 else gold)
  ridge((0,1.474,2.7),.21,.34,gold,c)
  ridge((0,1.54,2.7),.114,.207,'AAFAFF',c)
  for j in sides:
   for i in range(4):
    petal((.05*j,-.5,2.43-i*.074),(j*(.72-.075*i),-.338,2.798-i*.222),.136,'362164',c,bow=.047*j)
    ridge((j*(.61-.067*i),-.42,2.698-i*.207),.078,.138,'FEC260',c,.93*j)
   ball((j*.494,-.305,2.678),(.337,.222,.096),gold,c,0,-j*.49)
   for i in range(2):ball((j*(.275+.26*i),-.426+.164*i,2.55+.122*i),(.3,.18,.064),gold,c,0,-j*.51)
  ball((0,-.582,2.455),(.19,.079,.24),'9159E7')
  ring((0,-.65,2.455),.184,.231,.033,gold)
  star((0,-.683,2.455),.14,ivory)
  # Ellipse in an inclined orbital plane around the shell.
  def orbit(t):return (1.34*cos(t),.88+.77*sin(t),2.72+.43*cos(t)+.33*sin(t))
  tube([orbit(i*pi/32) for i in range(65)],[.032]*65,gold,c,4,8)
  for j in sides:ball(orbit(0 if j>0 else pi),(.132,.132,.132),'D3ABFF',c,5 if j>0 else 6)
  tube([(0,0,4.155),(0,0,4.24)],[.267,.321],gold,h,7,14)
  for i in range(7):
   a=i*2*pi/7
   tube([(.28*cos(a),.28*sin(a),4.219),(.377*cos(a),.377*sin(a),4.423)],[.118,.01],gold,h,7,6,True)
   bead((.373*cos(a),.373*sin(a),4.426),.048,'DAB1FE',h,7)
   bead((.322*cos(a),.322*sin(a),4.242),.062,'7251FF',h,7)
  star((0,0,4.518),.121,gold,h,7)
  star((0,1.14,2.34),.21,gold,'Tail_03')
 elif name=='cathulhu':
  for j in sides:
   tube([(.43*j,-.344,3.316),(.606*j,-.49,3.204),(.45*j,-.602,3.103),(.296*j,-.654,3.194),(.327*j,-.675,3.26)],[.117,.095,.081,.06,.011],'0CAB98',h)
   for i in range(3):crystal(.55*j,0,3.56+.13*i,.373*j,.02+.118*i,.114,'18BFB1',h)
   for i in range(3):
    petal(((.43+.022*i)*j,.05,3.54+.02*i),((.799+i*.064)*j,.06,3.316+.212*i),.146,'086269',h,bow=-.059*j)
   for i in range(3):
    petal((j*(.13+.16*i),-.435,2.776),(j*(.262+.249*i),-.619+.119*i,2.134+.26*i),.17,'0DA98E' if i%2 else '06696D',c,bow=.107*j)
   path=[(.29*j,.578,2.041),(.76*j,.694,1.925),(1.164*j,.727,2.178),(1.34*j,.723,2.644),(1.155*j,.692,2.96),(.916*j,.702,2.887),(.933*j,.716,2.67),(1.054*j,.73,2.69)]
   rr=[.24,.209,.185,.163,.13,.106,.062,.016]
   tube(path,rr,'088A78',c,8,14)
   for (x,y,z),r in zip(path[1:-1],rr[1:-1]):
    ring((x,y+r*.963,z),.496*r,.499*r,.114*r,'044655',c,fx=8)
    ball((x,y+r*.92,z),(.45*r,.34*r,.45*r),'AAFF66',c,8,n=8)
  jewel((0,-.674,2.451),.175,'A7FF44',c,'173957')
  ridge((0,-.768,2.463),.047,.118,ink,c)
  for i in range(9):
   a=(i-4)*.39
   ridge((.566*sin(a),.795,2.29+.529*cos(a)),.112,.211,'08826C',c,a)
   bead((.548*sin(a),.895,2.29+.516*cos(a)),.051,'4BEAC2',c)
  ball((0,.687,2.29),(.628,.231,.596),'063649',c,n=18)
  ring((0,.805,2.29),.525,.493,.105,'0C9D88')
  ball((0,.91,2.29),(.442,.13,.416),'B7FF2F',c,9,n=20)
  ball((0,1.04,2.29),(.066,.025,.366),'11192A',c,9,n=14)
  ball((.133,1.042,2.45),(.052,.03,.051),ivory,c,9)
 # Keep focal motifs above the tip of the tail. Collapse the ink strokes at rest.
 for ob,bone,fx,col in parts[start:]:
  for v in ob.data.vertices:
   p=v.co
   if name=='cathulhu' and fx!=8 and p.y>.29:p.z+=.235
   if name=='oni_ronin' and p.y>.43:p.z+=.246
   if name=='geode' and p.y>.42 and bone=='Chest':p.z+=.28
   if name=='oni_ronin' and p.z>3.82:
    p.y-=.16;p.x*=1.12
   if name=='ninja' and fx==1:p.x*=1.13
   if name=='death_moth' and bone==c and p.y>.43:
    p.x*=1.17
    if col=='552034':p.z-=.08
  ob.data.update()

# Continuous bevelled sections in the same longitudinal coordinates as CoatBake.
# Prefix @ requests a transfer from PlayableLegs in the Unity importer.
def section(sign,arm,t,q,y):
 if arm:
  a=1.33+t*1.09
  return (sign*(.35+.707107*(a+.052+q)),y-.014,2.95+.707107*(.052+q-a))
 z=.84*(1-t)
 return (sign*(.46+.129*t+q),y-.015-.053*t,z)
def welt(sign,arm,t,width,lift,col,shape,tilt=0):
 n=24;vs=[];fs=[]
 # Inner bevels terminate underneath the body. No visible gap at the seam.
 inner=-.038-.72*width
 profile=[(-1,inner),(-.95,.002),(-.68,lift*.84),(-.42,lift),(.55,lift),(.92,lift*.63),(1,inner+.002)]
 for i,(edge,extra) in enumerate(profile):
  for j in range(n):
   h=j*2*pi/n
   cut=tilt*cos(h)+(.055*cos(4*h) if shape==1 else .087*abs(cos(h)) if shape==2 else .046*cos(3*h) if shape==3 else 0)
   at=t+edge*width+cut
   rx=(.257+.09*at if arm else .344+.03*at)+extra
   ry=(.263+.122*at if arm else .37+.066*at)+extra
   vs.append(section(sign,arm,at,rx*cos(h),ry*sin(h)))
   b=i*n+j;l=i*n+(j+1)%n
   fs.append((b,l,(l+n)%(n*len(profile)),(b+n)%(n*len(profile))))
 if sign>0:fs=[f[::-1] for f in fs]
 part(vs,fs,col,'@arm' if arm else '@leg')
def pawfan(sign,arm,t,base,tip,spread,curved=False):
 bone='@arm' if arm else '@leg'
 for i in (-1,0,1):
  offset=.061*abs(i)
  x=.22 if arm else .27
  origin=section(sign,arm,t+offset,x,i*.119)
  end=section(sign,arm,t-(.247 if arm else .159)+offset,x+spread-.065*abs(i),i*.25)
  petal(origin,end,.104 if arm else .109,base if i else tip,bone,bow=sign*(.061 if curved else .012),depth=1.08)
def shapedTail(idx,A,B,C,D):
 bone='@tail'
 # Long extensions use the distal tail bone, so the tip stays flexible.
 for j in [-1,1]:
  if idx in (0,1,2,3,4,5,6,13,14,15,33):
   col={2:'555678',3:'FFFFFF',4:'FFF8E8',5:A,13:D,15:B}.get(idx,C)
   petal((.055*j,1.23,1.92),(.217*j,1.132,2.355),.117,col,bone,bow=-.053*j,depth=1.03)
   if idx==33:
    petal((.061*j,1.289,1.69),(.29*j,1.174,2.167),.139,'49B8F0',bone,bow=-.041*j,depth=1.12)
    petal((.054*j,1.331,1.69),(.235*j,1.35,2.026),.091,'CAFAFF',bone,bow=-.056*j,depth=1.12)
  elif idx in (7,9,16,19,20,22,24,25,29,32,35,37,39):
   col,tip={
    7:(D,C),9:('FF8BA2','67E5E7'),16:('537338','A9C747'),19:(A,D),
    20:('79153F',D),22:(B,D),24:(C,D),25:(B,C),29:(A,D),32:(C,D),
    35:('612031',gold),37:('EB2631','FF8535'),39:('065E75','14D5C5')}[idx]
   span=.43 if idx in (20,24,35,39) else .294
   height=2.363 if idx not in (35,37,39) else 2.19
   petal((j*.018,1.27,1.742),(span*j,1.149,height),.153,col,bone,bow=-j*.108,depth=.78)
   petal((j*.077,1.369,1.808),(span*.87*j,1.24,height-.004),.092,tip,bone,bow=-j*.096,depth=.72)
   if idx==39:
    petal((j*.056,1.244,1.652),(j*.306,1.314,1.865),.102,C,bone,bow=-j*.045,depth=.58)
   if idx==35:
    ball((.188*j,1.391,2.014),(.071,.036,.077),ink,bone,n=10)
    bead((.188*j,1.421,2.014),.037,ivory,bone)
  elif idx in (21,26,30,31,34,38):
   crystal(.04*j,1.23,1.773,j*.306,.426,.124,D if idx in (21,38,26) else C,bone)
  elif idx in (18,27,28,36):
   ridge((j*.097,1.408,1.789),.069,.169,gold if idx==36 else C,bone,.398*j)
 if idx in (0,1,2,3,4,5,6,13,14,15,33,37,32):
  tip={2:'555678',3:'FFFFFF',4:'FFF8E8',5:A,13:D,15:B,37:ivory,32:D}.get(idx,C)
  petal((0,1.213,2.052),(.056,1.046,2.573 if idx in (33,37,32) else 2.477),.18 if idx in (33,37) else .164,tip,bone,bow=.047,depth=1.02)
 if idx in (8,10,11,12,17,18,21,23,26,27,28,31,36,38):
  col={8:D,10:C,11:D,12:C,17:B,18:A,21:C,23:D,26:D,27:C,28:C,31:C,36:gold,38:gold}[idx]
  tube([(.164*cos(k*pi/10),1.255+.171*sin(k*pi/10),1.81-.05*sin(k*pi/10)) for k in range(21)],[.034]*21,col,bone,n=7)
 if idx==36:
  ridge((0,1.334,2.106),.139,.225,gold,bone)
  ridge((0,1.389,2.106),.071,.128,red,bone)
def costume(idx,A,B,C,D):
 shapedTail(idx,A,B,C,D)
 c='Chest';h='Head'
 for j in (-1,1):
  for arm in (False,True):
   if idx in (0,1,3,5,6,13,14,15):
    # Fur at the lateral seam, smaller than a garment cuff.
    col={3:'FFFFFF',5:A,13:D,15:B}.get(idx,C)
    petal(section(j,arm,.73,.21,0),section(j,arm,.534,.383 if arm else .445,.044),.079,col,'@arm' if arm else '@leg',bow=-.023*j,depth=1.24)
   elif idx in (7,8,9,10,11,12):
    if idx in (8,9,11):welt(j,arm,.59,.033,.028,D if idx==8 else C,2)
   elif idx>=16:
    bone='@arm' if arm else '@leg'
    cut={16:3,17:0,18:0,19:2,20:1,21:2,22:3,23:0,24:3,25:2,26:0,27:0,28:0,29:2,30:1,31:3,32:3,33:1,34:1,35:2,36:2,37:2,38:2,39:3}[idx]
    col,edging={
     16:('70352A','D28421'),17:(C,'987253'),18:(B,A),19:(B,gold),20:(B,'F43662'),21:(B,C),
     22:(B,D),23:(B,D),24:(A,D),25:(B,C),26:(B,D),27:(B,'AAAAAE'),28:(B,C),29:('8A471B',D),
     30:(B,C),31:(B,C),32:('6A1335',C),33:('25639D','9AF5FF'),34:('34205B','DF92FF'),
     35:('3A1030',gold),36:('451731',gold),37:('97203B',gold),38:('331955',gold),39:('064862',C)}[idx]
    # Match each border to the painted wrist and ankle motif.
    t={16:.63,17:.27,19:.156,20:.279,21:.257,22:.681,23:.51,24:.324,26:.341,27:.464,28:.551,29:.284,30:.61,31:.202,32:.24,33:.279,34:.35,35:.137,36:.278,37:.212,38:.203,39:.234}.get(idx,.194)
    lean=.057*j if idx in (17,23,27) else 0
    welt(j,arm,t,.077,.047,col,cut,lean)
    welt(j,arm,t+.061,.022,.057,edging,cut,lean)
    if idx in (19,24,29,30,32,33,34,38,39):
     base,high,width={
      19:(A,D,.233),24:(C,D,.285),29:(A,D,.272),30:(B,D,.269),32:(C,D,.255),
      33:('81D6F8',C,.269),34:('9441D1',D,.311),35:('D35019',gold,.256),
      36:('79162F','D82531',.252),37:('DF2832',ivory,.26),38:('E98D22','FFE78B',.266),39:('0BA49B','66FFD5',.29)}[idx]
     pawfan(j,arm,t+(.07 if idx==39 else .049),base,high,width,idx in (24,29,32,33,35,37,38,39))
    if idx==35 and arm:
     petal(section(j,arm,.312,.219,0),section(j,arm,-.038,.557,0),.132,'481329',bone,bow=-j*.095,depth=.71)
     petal(section(j,arm,.277,.227,-.079),section(j,arm,.008,.471,-.072),.081,'FF921D',bone,bow=-j*.061)
    if idx==37 and arm:
     plume([section(j,arm,.26,.208,.066),section(j,arm,.124,.368,.117),section(j,arm,-.117,.423,.167),section(j,arm,-.263,.51,.188)],[.076,.103,.059,.004],red,bone)
    if idx in (36,38):
     welt(j,arm,.603,.035,.031,edging,2)
    if idx in (18,23,26):
     welt(j,arm,t+.215,.039,.033,C,cut,lean)
    if idx in (36,37,38,39):
     pos=section(j,arm,t+.018,0,-(.318+.107*t if arm else .422+.063*t))
     ridge(pos,.069,.11,edging,bone,(-.785*j if arm else 0))
     if idx in (36,38,39):bead((pos[0],pos[1]-.049,pos[2]),.039,D if idx==39 else 'FFF2C0',bone)
  if idx==25:
   for k in range(2):
    tube([(.158*j,-.612,2.489),(.58*j,-.451,2.652-.216*k),(.91*j,-.24,2.791-.292*k)],[.064,.091,.009],B,c,n=7)
  if idx==27:
   tube([(.27,-.679,2.049),((.256+.153*j),-.64,2.267),(.34*j,-.511,2.65)],[.035,.032,.031],B,c)
  if idx==30:
   crystal(j*.35,-.407,2.339,j*.215,.411,.137,D,c)
  if idx==32:
   for i in range(2):
    petal((j*(.148+.218*i),-.536,2.299),((.546+.238*i)*j,-.297,2.868-.154*i),.155,[C,D][i],c,bow=.104*j,depth=.8)
  if idx==33:
   for m in range(3):
    petal((.17*j,-.494,2.51-m*.162),((.54-.081*m)*j,-.55,2.028-.177*m),.108,'D5E6FF' if m%2 else 'F9FCFF',c,bow=.055*j,depth=.8)
  if idx==34:
   for m in range(3):
    ridge((j*(.41-.071*m),-.53-.048*m,2.32-.22*m),.107,.219,['9130DC','D283FF','61DBFF'][m],c,.59*j)
   crystal(.096*j,-.397,3.924,.088*j,.325,.112,'9F44E4',h)
  if idx==35:
   for i in range(3):
    petal((.18*j,-.523,2.43-i*.22),((.525-.06*i)*j,-.522-.063*i,2.079-i*.257),.137,['7E2420','C45318','FD9829'][i],c,bow=.065*j)
  if idx==36:
   for m in range(3):
    path=[(.01*j,-.706,1.731+m*.216),(.29*j,-.661,1.787+m*.215),(.506*j,-.504,1.895+m*.201),(.647*j,-.288,1.958+m*.176)]
    tube(path,[.051,.067,.056,.021],'72112A',c,n=8)
    tube([(x,y-.022,z-.041) for x,y,z in path],[.023,.031,.025,.01],gold,c,n=7)
   petal((j*.492,-.414,3.63),(j*.732,-.336,3.154),.139,'941932',h,bow=.096*j)
   petal((j*.514,-.461,3.421),(j*.706,-.401,3.071),.075,gold,h,bow=.051*j)
  if idx==37:
   for k in range(2):
    path=[(.095*j,-.551,2.736),(.344*j,-.523,2.61),(.592*j,-.406,2.502),(.793*j,-.295,2.438+k*.153)]
    plume([(x,y,z+.078*k) for x,y,z in path],[.08,.171,.122,.009],['931433','F52E33'][k],c,depth=.73)
   petal((.412*j,.308,2.766),(1.08*j,.54,2.222),.127,red,c,bow=.141*j)
  if idx==38:
   for m in range(3):
    petal((j*.224,-.51,2.51-m*.08),(j*(.912-.086*m),-.235,2.66-m*.208),.136,'482281' if m==1 else '231849',c,bow=.155*j,depth=.77)
   petal((.38*j,.172,2.631),(.904*j,.212,2.926),.218,'351966',c,bow=-.076*j)
   for k in range(3):
    petal((j*(.354+.061*k),.07,2.614-k*.061),(j*(.982+.094*k),.117,3.113-.183*k),.102,gold if k!=1 else 'FFDB7C',c,bow=.059*j)
   ridge((j*.384,-.449,3.889),.086,.149,gold,h,j*.35)
  if idx==39:
   for i in range(4):
    petal((.233*j,-.57,2.465-i*.217),((.718-.021*i)*j,-.347,2.659-i*.292),.119,'0A555E',c,bow=.145*j,depth=.81)
    bead(((.525-.016*i)*j,-.511-i*.021,2.402-.208*i),.047,'8DFF7F',c)
   petal((.392*j,-.503,3.843),(.075*j,-.566,3.748),.046,'09AD9F',h,bow=.031*j)
 if idx==27:
  jewel((.27,-.685,2.05),.133,D,c,'526072')
 if idx==29:
  ring((0,-.67,1.86),.272,.272,.029,D,c)
 if idx==31:
  ball((0,-.677,1.86),(.141,.093,.141),D,c,n=12)
 if idx in (36,37):
  loop(1.279,.759,.673,.077,'8A1635','Hips')
  for z in (1.212,1.341):loop(z,.741,.681,.026,gold,'Hips')
  ridge((0,-.761,1.272),.159,.134,gold,'Hips')
  ridge((0,-.816,1.272),.087,.071,red,'Hips')
 if idx==38:
  for i in range(8):
   a=i*pi/4
   ridge((.294*sin(a),-.651-.049*cos(a+pi),1.895+.294*cos(a)),.043,.176 if i%2==0 else .122,'FFDA79',c,a)
  ridge((0,-.704,1.895),.127,.224,gold,c)
  ridge((0,-.757,1.895),.079,.145,'82FFFF',c)

def ornaments(name):
 idx=names.index(name)
 _,_,A,B,C,D=(d/'Skins.txt').read_text().splitlines()[idx].split()
 features(idx,A,B,C,D)
 if idx<16:common(idx,A,B,C,D)
 if 14<=idx<25:rare(idx,A,B,C,D)
 if 25<=idx<33:epic(idx,A,B,C,D)
 if idx>=33:hero(idx,A,B,C,D)
 costume(idx,A,B,C,D)
 for ob,_,_,_ in parts:ob.data.update()
 export(name)
 for ob,_,fx,_ in parts:
  if fx==2:ob.hide_render=True
def export(name):
 with (d/(name+'.bin')).open('wb') as f:
  for ob,bone,fx,color in parts:
   mesh=ob.data
   mesh.calc_loop_triangles()
   vs=mesh.vertices;ts=mesh.loop_triangles
   f.write(struct.pack('<16s4i',bone.encode(),fx,int(color,16),len(vs),len(ts)))
   for v in vs:f.write(struct.pack('<6f',*v.co[:],*v.normal[:]))
   for t in ts:f.write(struct.pack('<3i',*t.vertices[:]))
def clear():
 for ob,_,_,_ in parts:
  mesh=ob.data
  bpy.data.objects.remove(ob,do_unlink=True)
  bpy.data.meshes.remove(mesh)
 parts.clear()
for name in (args or names):
 c.ortho_scale=5.10 if name in names[33:] else 4.81
 ornaments(name)
 render(name,True)
 clear()
