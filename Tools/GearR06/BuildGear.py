"""Generate the eight sumo accessories in the neutral R06 export's mesh space.
Run with Blender in background on Character_PawArena_UnityExport.blend.
The resulting files are intermediate assets for GearR06Builder in Unity.
"""
from pathlib import Path
import sys, struct, math, json
from math import cos, sin, pi, sqrt
import bpy, bmesh
from mathutils import Vector, Matrix

out=Path('UserSettings/GearR06').resolve()
(out/'Icons').mkdir(parents=True,exist_ok=True)
scene=bpy.context.scene
cat=next(x for x in scene.objects if x.type=='MESH')
for ob in scene.objects:ob.hide_render=True
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
gear=['Hachimaki','Topknot','Black_Mawashi','Indigo_Mawashi','Crimson_Mawashi',
      'Kesho_Mawashi','Yokozuna_Rope','Gyoji_Fan']
parts=[]
materials={}
gold='FFBF38';pale='FFE594';ochre='B4601B';red='E9163D';wine='7C112F'
white='FFFCF0';pearl='D3D7F2';ink='15162D';purple='7733CE'
def surface(name):
 if name not in materials:
  m=bpy.data.materials.new(name)
  m.use_nodes=True
  b=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
  b.inputs['Base Color'].default_value=tuple((int(name[i:i+2],16)/255)**2.2 for i in (0,2,4))+(1,)
  b.inputs['Metallic'].default_value=.62 if name in (gold,pale,ochre) else 0
  b.inputs['Roughness'].default_value=.34 if name in (gold,pale,ochre) else .61
  materials[name]=m
 return materials[name]
def part(vertices,faces,col,flat=False):
 mesh=bpy.data.meshes.new('R06')
 mesh.from_pydata(vertices,[],faces)
 mesh.update()
 bm=bmesh.new()
 bm.from_mesh(mesh)
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 bmesh.ops.triangulate(bm,faces=list(bm.faces))
 bm.to_mesh(mesh);bm.free()
 for face in mesh.polygons:face.use_smooth=not flat
 mesh.materials.append(surface(col))
 mesh.update()
 obj=bpy.data.objects.new('Panel',mesh)
 scene.collection.objects.link(obj)
 parts.append((obj,col))

def loft(rows,col,closed=False,flat=False):
 n=len(rows[0]);m=len(rows)
 fs=[]
 for i in range(m if closed else m-1):
  for j in range(n):
   a=i*n+j;b=i*n+(j+1)%n
   fs.append((a,b,(b+n)%(m*n),(a+n)%(m*n)))
 if not closed:fs.extend([tuple(reversed(range(n))),tuple(range(n*(m-1),n*m))])
 part([v for row in rows for v in row],fs,col,flat)
def ball(center,size,col,tilt=0,n=12):
 rot=Matrix.Rotation(tilt,3,'Y')
 rows=[]
 for i in range(n//2+1):
  angle=.045+i*(pi-.09)/(n//2)
  rows.append([Vector(center)+rot@Vector((size[0]*sin(angle)*cos(a),size[1]*sin(angle)*sin(a),size[2]*cos(angle))) for a in angles(n)])
 loft(rows,col)
def angles(n):return [i*2*pi/n for i in range(n)]
def tube(path,r,col,n=9,depth=1,closed=False):
 pts=list(map(Vector,path))
 if len(pts)>=4 and len(pts)<10 and not closed:
  # Round the turns of the cloth, hair and rope using a Catmull-Rom centreline.
  weights=r if isinstance(r,list) else [r]*len(pts)
  new=[];sizes=[]
  for i in range(len(pts)-1):
   a,b,c,d=pts[max(0,i-1)],pts[i],pts[i+1],pts[min(len(pts)-1,i+2)]
   for t in (0,.333,.667):
    new.append(.5*((2*b)+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t))
    sizes.append(weights[i]*(1-t)+weights[i+1]*t)
  pts=new+[pts[-1]];r=sizes+[weights[-1]]
 rows=[]
 ref=Vector((0,1,0))
 for i,p in enumerate(pts):
  end=(i+1)%len(pts) if closed else min(i+1,len(pts)-1)
  start=i-1 if i or closed else 0
  t=(pts[end]-pts[start]).normalized()
  if abs(t.dot(ref))>.97:ref=Vector((0,0,1))
  side=t.cross(ref).normalized()
  normal=side.cross(t).normalized()
  radius=r[i] if isinstance(r,list) else r
  rows.append([p+radius*(cos(a)*depth*normal+sin(a)*side) for a in angles(n)])
 loft(rows,col,closed)
def ring(x,y,z,rx,rz,r,col):
 tube([(x+rx*cos(a),y,z+rz*sin(a)) for a in angles(32)],r,col,8,closed=True)
def diamond(x,y,z,w,h,col):
 part([(x,y-.036,z),(x,y+.036,z),(x-w,y,z),(x,y,z+h),(x+w,y,z),(x,y,z-h)],
      [(i,2+j,2+(j+1)%4) for i in (0,1) for j in range(4)],col,True)
def band(cx,cy,z,rx,ry,width,height,col,wave=lambda a:0,twist=0):
 rows=[]
 for a in angles(12 if rx<.12 else 24 if rx<.25 else 56):
  row=[]
  for b in angles(6 if rx<.12 else 12):
   dr=width*math.copysign(abs(cos(b))**.54,cos(b))
   dz=height*math.copysign(abs(sin(b))**.65,sin(b))
   row.append((cx+(rx+dr)*sin(a),cy-(ry+dr)*cos(a),z+wave(a)+dz+twist*dr))
  rows.append(row)
 loft(rows,col,True)
def tassel(x,y,z,r,length,col):
 tube([(x,y,z),(x,y,z-.054),(x,y,z-length)],[r*.57,r*.53,r],col,9)
 band(x,y,z-.049,r*.6,r*.6,.013,.018,gold)
 for i in (-1,0,1):
  tube([(x+i*r*.25,y-.49*r,z-.078),(x+i*r*.53,y-.855*r,z-length+.008)],[.008,.013],pale if col==gold else 'AA68FB',6)
def cloth_knot(x,y,z,col,shade,trim,sign,scale):
 def p(dx,dy,dz):return (x+sign*dx*scale,y+dy*scale,z+dz*scale)
 for j in (0,1):
  a=.12 if j else -.125
  path=[p(.024*j,-.036*j,.043*j),p(.131,-.024-.047*j,.036+a*.45),p(.24,-.044-.018*j,a),p(.37,-.082,a-.149),p(.415,-.11,a-.201)]
  tube(path,[u*scale for u in (.078,.09,.094,.112,.119)],col,12,.44)
  if trim:tube([p(.353,-.083,a-.137),p(.385,-.102,a-.171)],[.119*scale,.122*scale],trim,12,.52)
 ball(p(.026,0,.016),(.147*scale,.121*scale,.129*scale),shade,.3*sign)
 ball(p(0,-.051,0),(.103*scale,.108*scale,.153*scale),col,-.31*sign)

def headband():
 band(0,-.018,3.851,.636,.573,.041,.092,white,lambda a:-.031*cos(a)+.032*sin(a))
 band(0,-.021,3.808,.649,.587,.03,.037,pearl,lambda a:-.015*cos(a)+.037*sin(a))
 band(0,-.019,3.901,.622,.557,.036,.038,'F5F1E3',lambda a:-.023*cos(a)+.056*sin(a))
 ball((0,-.642,3.832),(.097,.022,.084),red,n=22)

 cloth_knot(-.526,.363,3.89,white,pearl,None,-1,.97)
def knot():
 # Anchor the roll at the back of the skull, leaving the crest and crown free.
 start=len(parts)
 ball((0,.311,4.009),(.356,.291,.168),ink,n=20)
 for i in range(-4,5):
  u=i/4
  tube([(.296*u,.109+.012*u,4.015-.098*abs(u)+.006*u),(.278*u,.31,4.115-.083*abs(u)),(.227*u,.469,4.156-.049*abs(u)),(.103*u,.48+.018*u,4.258+.009*u)],
       [.088,.092,.072,.044],'303049' if i%2 else '24233B',9)
 for i in range(3):band(0,.467,4.205+.046*i,.153,.151,.031,.027,[ochre,gold,ochre][i])
 for i in range(-3,4):
  u=i/3
  tube([(.093*u,.462,4.286),(.167*u,.466,4.411),(.251*u,.576,4.507-.055*abs(u)),(.245*u,.681,4.458-.044*abs(u)),(.266*u,.734,4.345+.019*u)],
       [.037,.086,.098,.077,.037],'252441' if i%2 else '3E3A59',10)
 ball((0,.633,4.242),(.066,.036,.066),red)
 for ob,_ in parts[start:]:
  for v in ob.data.vertices:
   v.co.y+=.055+.26*(v.co.z-4.05)
   v.co.z-=.043
  ob.data.update()
def sash(style):
 base,shade,hi=[('28273C','131326','45455E'),('4830AE','271970','7854E0'),('CB1532','780E29','FC3447')][style]
 band(0,-.02,1.31,.779,.716,.065,.177,base,lambda a:.049*sin(a)-.036*cos(2*a))
 band(0,-.019,1.404,.808,.752,.04,.063,hi,lambda a:.109*sin(a+.51)-.018*cos(a))
 band(0,-.02,1.232,.828,.761,.043,.052,shade,lambda a:-.068*sin(a-.14))
 band(0,-.023,1.167,.79,.728,.049,.044,base,lambda a:.045*sin(a)-.033*cos(a))
 if style==1:
  band(0,-.022,1.296,.853,.782,.021,.018,'A697FF',lambda a:-.069*sin(a-.14))
 if style==2:
  for j in (-1,1):
   for k in range(-2,3):
    a=k*.31
    diamond(.856*sin(a),-.02+j*.821*cos(a),1.296-.064*sin(a),.078 if not k else .048,.112 if not k else .071,gold)
 cloth_knot(.699,.397,1.317,base,shade,gold if style==2 else None,1,.946)

def apron():
 # Flared front, arched sides and silk fringe. Keep a gap behind for Tail_01.
 band(0,-.02,1.327,.795,.728,.084,.166,wine)
 band(0,-.019,1.421,.831,.756,.059,.085,red,lambda a:.091*sin(a))
 band(0,-.023,1.324,.877,.808,.029,.027,gold,lambda a:.082*sin(a))
 cloth_knot(.677,.423,1.342,red,wine,gold,1,.91)
 def panel(x,z,offset=0):
  return (x,-.802+.40*x*x+.061*(z-.69)+offset,z)
 rows=[]
 for k in range(25):
  u=k/12-1
  rows.append([panel(u*w,z,y) for w,z,y in [(.574,.535,.018),(.595,.562,-.008),(.583,.654,-.011),(.491,1.253,-.061),(.478,1.354,-.064),(.458,1.366,.096),(.562,.541,.108)]])
 loft(rows,red)
 for z,w in ((.61,.581),(1.272,.521)):
  tube([panel(w*i/14,z+.043*(i/14)**2,-.089 if z>1 else -.027) for i in range(-14,15)],.031,gold)
 for j in (-1,1):
  tube([panel(j*.588,.549,-.013),panel(j*.498,1.281,-.028)],.035,gold)
  ball(panel(.445*j,1.181,-.08),(.066,.055,.069),pale)
  tassel(j*.466,-.803,1.135,.074,.274,gold)
 for i in range(-6,7):
  x=i*.085
  tassel(x,panel(x,.57)[1],.585+.039*(i/6)**2,.047,.125+.034*(1-abs(i)/6),gold)
 for i in range(-2,3):
  tube([panel(.169*i+.093*cos(a*pi/12),.682+.073*sin(a*pi/12),-.04) for a in range(13)],.016,'FF8143',6)
 ring(0,-.829,1.015,.202,.196,.022,gold)
 ball((0,-.853,.964),(.098,.032,.068),gold)
 for j in [-1,1]:
  for k in [0,1]:
   ball((j*(.049+.068*k),-.854,1.114-.046*k),(.035,.032,.046),pale,tilt=.34*j)

def rope():
 # Three continuous strands. The rear knot sits above the tail hinge.
 for k,tint in enumerate([white,'FFF0C9','F4D9A0']):
  path=[]
  for a in angles(240):
   phase=14*a+2*pi*k/3
   dr=.085*cos(phase)
   path.append(((.823+dr)*sin(a),-.01-(.737+dr)*cos(a),1.368-.079*cos(a)+.086*sin(phase)))
  tube(path,.104,tint,n=9,closed=True)
 for j in [-1,1]:
  tube([(0,.75,1.476),(.285*j,.745,1.679),(.465*j,.671,1.803),(.624*j,.59,1.702),(.578*j,.572,1.511),(.34*j,.674,1.45),(.06*j,.849,1.487)],
       [.094,.096,.114,.098,.111,.112,.078],'FFF4D4',n=10)
  for sign in (-1,1):
   x=j*.416;y=.755*sign
   for k in range(3):
    dx=1 if k%2==0 else -1
    tube([(x-dx*.051,y+sign*.032*k,1.298-k*.171),(x+dx*.068,y+sign*(.032*k+.015),1.074-k*.171)],[.095,.099],white if k!=1 else 'F5E5DA',8,depth=.185)
   tube([(x,.789*sign,1.336),(x,.807*sign,1.19)],[.069,.062],gold,n=10)
 ball((0,.862,1.516),(.209,.151,.18),'F9DFB4',n=16)
 for i in range(-1,2):
  tube([(i*.081,.819,1.369+i*.022),(i*.081,.994,1.424),(i*.081,1.002,1.619),(i*.081,.794,1.67+i*.019)],[.052]*4,white)
def fan():
 # Right hand is on negative X in the original R06 bind mesh.
 origin=Vector((-1.887,-.227,1.452))
 axis=Vector((-.709,0,.705))
 cross=Vector((.705,0,.709))
 def p(x,y,z):return origin+axis*z+cross*x+Vector((0,y,0))
 def disc(x,y,z,r,dep,col):
  ball(p(x,y,z),(r,dep,r),col,n=18)
 def grip(z0,z1,r,col):
  tube([p(0,0,z0),p(0,0,z1)],r,col,14)
 grip(-.226,1.349,.055,'412135')
 for z in [-.207,.33,1.321]:grip(z-.047,z+.047,.078,gold)
 disc(0,0,.9,.459,.068,'0E463A')
 ring(*p(0,0,.9),.444,.444,.039,gold)
 for j in [-1,1]:
  tube([p(0,j*.067,.376),p(0,j*.067,1.331)],.032,ochre,n=10)
  disc(.195,j*.061,.918,.125,.027,gold)
  # A tapered crescent on both faces.
  tube([p(-.155+.126*cos(a*.1*pi),j*.065,.926+.127*sin(a*.1*pi)) for a in range(5,16)],
       [.008+.039*sin((i-5)*.1*pi) for i in range(5,16)],pale,n=9)
  for t in [.648,1.162]:diamond(*p(j*.134,j*.051,t),.042,.067,gold)
 for i in range(4):grip(.146+i*.039,.179+i*.039,.08,purple if i%2 else '57238D')
 for j in (-1,1):
  x,y,z=p(.045*j,-.052,.256)
  tube([(x,y,z),(x-.127-.056*j,y-.051,z-.062),(x-.175-.077*j,y-.073,z-.221),(x-.127-.092*j,y-.085,z-.115*j-.326)],.031,purple)
  tassel(x-.127-.092*j,y-.085,z-.115*j-.326,.082,.224,purple)

def setup():
 scene.render.engine='CYCLES'
 scene.cycles.samples=10;scene.cycles.use_denoising=True
 scene.cycles.max_bounces=3
 scene.render.resolution_percentage=100
 scene.render.resolution_x=scene.render.resolution_y=512
 scene.render.image_settings.file_format='PNG'
 scene.render.image_settings.color_mode='RGBA'
 scene.render.film_transparent=True
 scene.render.use_compositing=False
 scene.render.use_sequencer=False
 scene.world=bpy.data.worlds.new('Gear Studio');scene.world.use_nodes=True
 scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.65,.74,.88,1)
 cam=bpy.data.cameras.new('Icon')
 camera=bpy.data.objects.new('Icon',cam);scene.collection.objects.link(camera)
 cam.type='ORTHO';scene.camera=camera
 for p,w in [((-3,-5,5.2),460),((4,-4,2.5),243),((1,3.2,4.6),560)]:
  data=bpy.data.lights.new('Silk','AREA');data.energy=w;data.shape='DISK';data.size=4.3
  light=bpy.data.objects.new('Softbox',data);scene.collection.objects.link(light)
  light.location=p;light.rotation_euler=(Vector((0,0,2))-light.location).to_track_quat('-Z','Y').to_euler()
def icon(name):
 camera=scene.camera
 pts=[v.co.copy() for ob,col in parts for v in ob.data.vertices]
 rot=(-Vector((.22,-1,.35 if name not in ('Topknot','Gyoji_Fan') else .14))).to_track_quat('-Z','Y')
 projected=[rot.inverted()@p for p in pts]
 lo=Vector([min(p[i] for p in projected) for i in range(3)])
 hi=Vector([max(p[i] for p in projected) for i in range(3)])
 camera.rotation_euler=rot.to_euler()
 camera.location=rot@((lo+hi)*.5+Vector((0,0,7)))
 camera.data.ortho_scale=max(hi.x-lo.x,hi.y-lo.y)*1.125
 scene.render.filepath=str(out/'Icons'/('Icon_'+name+'.png'))
 bpy.ops.render.render(write_still=True)

def export(name):
 with (out/(name+'.bin')).open('wb') as f:
  for ob,col in parts:
   mesh=ob.data
   mesh.calc_loop_triangles()
   f.write(struct.pack('<3i',int(col,16),len(mesh.vertices),len(mesh.loop_triangles)))
   for v in mesh.vertices:f.write(struct.pack('<6f',*v.co[:],*v.normal[:]))
   for t in mesh.loop_triangles:f.write(struct.pack('<3i',*t.vertices[:]))

def run():
 setup()
 audit={}
 if '--qa' in args:
  sys.path.insert(0,args[args.index('--qa')+1])
  import qa_check,review_shots
 for i,name in enumerate(gear):
  if i==0:headband()
  elif i==1:knot()
  elif i<=4:sash(i-2)
  elif i==5:apron()
  elif i==6:rope()
  else:fan()
  if 2 <= i <= 6:
   # Raise the entire waist set by ~5 cm in R06, including the knot and fringe.
   for ob,_ in parts:
    ob.data.transform(Matrix.Translation((0,0,.105)))
    ob.data.update()
  if '--qa' in args:
   names=[o.name for o,_ in parts]
   result=qa_check.run(objects=names+[cat.name],profile='game',eps=.0001,tol=.03,uv=False)
   audit[name]={k:result[k] for k in ['errors','warnings','pass']}
   (out/'QA.json').write_text(json.dumps(audit,indent=1))
   if '--views' in args:
    for mode in ('random','wire'):
     review_shots.run(objects=names,mode=mode,views=['front','back','three_quarter'],res=196,out=str(out/(name+'_'+mode+'.png')))
  export(name)
  if '--skip-icons' not in args:icon(name)
  for ob,col in parts:
   mesh=ob.data
   bpy.data.objects.remove(ob,do_unlink=True)
   bpy.data.meshes.remove(mesh)
  parts.clear()
if __name__=='__main__':run()
