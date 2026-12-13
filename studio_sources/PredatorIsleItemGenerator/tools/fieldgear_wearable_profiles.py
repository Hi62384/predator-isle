"""Original connected wearable exterior profiles. No working safety-device design."""
import math, bpy
from mathutils import Vector

def install(api):
 begin,mesh,box,tube,lathe,cyl,material=[api[k] for k in ['begin','mesh','box','tube','lathe','cyl','material']]
 M=api['M'];plate=api['plate']
 material('Boot oiled leather',(.12,.075,.039),0,.77,'leather')
 material('Tank painted alloy',(.19,.225,.22),.35,.45)
 material('Mask optical glass',(.34,.46,.48),.03,.10)
 M['Mask optical glass'].node_tree.nodes.get('Principled BSDF').inputs['Alpha'].default_value=.38
 M['Mask optical glass'].surface_render_method='DITHERED'
 def loft(name,rings,mat,n=32,cap=True):
  v=[];f=[]
  for z,cx,cy,rx,ry in rings:
   for i in range(n):
    a=math.tau*i/n;v.append((cx+rx*math.cos(a),cy+ry*math.sin(a),z))
  for j in range(len(rings)-1):
   for i in range(n):a=j*n+i;b=j*n+(i+1)%n;f.append((a,b,b+n,a+n))
  if cap:f.extend([tuple(reversed(range(n))),tuple((len(rings)-1)*n+i for i in range(n))])
  o=mesh(name,v,f,mat,True)
  if cap:o.data.polygons[-1].use_smooth=False;o.data.polygons[-2].use_smooth=False
  return o
 def curve(points,steps=8):
  pts=[Vector(p) for p in points];out=[]
  for j in range(len(pts)-1):
   a=pts[max(0,j-1)];b=pts[j];c=pts[j+1];d=pts[min(len(pts)-1,j+2)]
   for k in range(steps):
    t=k/steps;out.append(tuple(.5*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t)))
  return out+[tuple(pts[-1])]
 def ribbon(name,points,width,mat):
  # Consistent width in X; closed thickness. Use for vertical webbing routes.
  v=[];f=[];d=.0017
  for x,y,z in points:v.extend([(x-width/2,y-d,z),(x+width/2,y-d,z),(x+width/2,y+d,z),(x-width/2,y+d,z)])
  for j in range(len(points)-1):
   for k in range(4):a=j*4+k;b=j*4+(k+1)%4;f.append((a,b,b+4,a+4))
  f.extend([(3,2,1,0),tuple((len(points)-1)*4+i for i in range(4))]);return mesh(name,v,f,mat,True)
 def contacts(checks):
  # Explicit actual surface proximity, not node existence.
  import bpy,json
  from mathutils.bvhtree import BVHTree
  rows=[]
  for name,point,target,tolerance in checks:
   target.data.calc_loop_triangles();verts=[target.matrix_world@v.co for v in target.data.vertices]
   tree=BVHTree.FromPolygons(verts,[tuple(t.vertices) for t in target.data.loop_triangles],all_triangles=True)
   nearest=tree.find_nearest(Vector(point));gap=nearest[3] if nearest else 1e9
   rows.append({'id':name,'gap_m':gap,'max_gap_m':tolerance,'passed':gap<=tolerance})
  api['root']['connection_validation']=json.dumps(rows)
  if not all(x['passed'] for x in rows):raise ValueError('Wearable contact failure '+str(rows))
 def boots():
  begin('climbing_footwear');checks=[]
  rows=[(.018,.052,.127,-.024),(.032,.056,.130,-.022),(.055,.054,.117,-.014),(.080,.050,.098,-.001),(.107,.044,.075,.020),(.135,.041,.052,.043),(.17,.043,.048,.046),(.202,.043,.048,.046)]
  def dims(z):
   for i in range(len(rows)-1):
    if rows[i][0]<=z<=rows[i+1][0]:
     t=(z-rows[i][0])/(rows[i+1][0]-rows[i][0]);return tuple(rows[i][k]*(1-t)+rows[i+1][k]*t for k in [1,2,3])
   return rows[-1][1:]
  for side in [-1,1]:
   cx=side*.082;N=32;v=[];f=[]
   allrows=rows+[(.202,.037,.041,.046),(.188,.037,.041,.046),(.16,.035,.039,.046)]
   for z,rx,ry,cy in allrows:
    for i in range(N):
     angle=math.tau*i/N;x=rx*math.cos(angle);y=cy+ry*math.sin(angle)
     # Slight anatomical toe asymmetry and waist narrowing.
     x*=1-.05*side*math.sin(angle);v.append((cx+x,y,z))
   for j in range(len(allrows)-1):
    for i in range(N):a=j*N+i;b=j*N+(i+1)%N;f.append((a,b,b+N,a+N))
   f.append(tuple(reversed(range(N))));f.append(tuple((len(allrows)-1)*N+i for i in range(N)))
   upper=mesh('Continuous boot upper '+str(side),v,f,'Boot oiled leather',True)
   # A shaped outsole follows the same last instead of a floating oval base.
   sole=[]
   for i in range(32):
    angle=math.tau*i/32;sole.append((cx+.058*math.cos(angle)*(1-.05*side*math.sin(angle)),-.023+.134*math.sin(angle)))
   outsole=plate('Shaped outsole '+str(side),sole,.017,'Charcoal rubber',(0,0,.012),.003)
   checks.append(('Upper meets sole '+str(side),(cx+.052,-.024,.018),outsole,.004))
   for yy in [-.126,-.09,-.05,-.01,.03,.07]:
    for ss in [-1,1]:
     half=.058*math.sqrt(max(0,1-((yy+.023)/.134)**2));box('Seated tread lug',(cx+ss*max(.009,half-.014),yy,.003),(.021,.017,.008),'Charcoal rubber',.002)
   # Tongue and lace placement are sampled from the actual curved vamp surface.
   def front(x,z):
    rx,ry,cy=dims(z);return cy-ry*math.sqrt(max(0,1-(x/rx)**2))-.0013
   tongue=[];tf=[]
   for j in range(12):
    z=.071+j*.0108
    for x in [-.019,.019]:tongue.append((cx+x,front(x,z),z))
   for j in range(11):a=j*2;tf.append((a,a+1,a+3,a+2))
   o=mesh('Fitted lace tongue '+str(side),tongue,tf,'Boot oiled leather',True);mod=o.modifiers.new('Tongue thickness','SOLIDIFY');mod.thickness=.001;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
   for i in range(6):
    z=.087+i*.017
    for xx in [-.026,.026]:
     cyl('Seated eyelet',(cx+xx,front(xx,z)-.0007,z),.0023,.002,'Dark alloy','Y',8,0)
     checks.append(('Eyelet seated '+str(side)+' '+str(i)+' '+str(xx),(cx+xx,front(xx,z),z),upper,.004))
    if i<5:
     for sign in [-1,1]:
      pts=[]
      for j in range(9):
       t=j/8;x=sign*(-.026+.052*t);zz=z+.017*t;pts.append((cx+x,front(x,zz)-.001,zz))
      tube('Crossed surface following lace',pts,.0011,'Charcoal rubber')
   for zz in [.042,.064]:
    rx,ry,cy=dims(zz);tube('Toe seam',[(cx+rx*math.cos(-2.9+2.65*i/20)*(1-.05*side*math.sin(-2.9+2.65*i/20)),cy+ry*math.sin(-2.9+2.65*i/20)-.0009,zz) for i in range(21)],.00055,'Boot oiled leather')
   tube('Bound ankle opening',[(cx+.043*math.cos(math.tau*i/24),.046+.048*math.sin(math.tau*i/24),.202) for i in range(25)],.0018,'Boot oiled leather')
  contacts(checks)
 def mask():
  begin('dive_mask');checks=[]
  outline=[(-.038,-.022),(-.041,.009),(-.031,.027),(-.005,.031),(.029,.022),(.035,.005),(.028,-.022)]
  for iteration in range(2):
   smooth=[]
   for i,a in enumerate(outline):
    b=outline[(i+1)%len(outline)];smooth.extend([(.75*a[0]+.25*b[0],.75*a[1]+.25*b[1]),(.25*a[0]+.75*b[0],.25*a[1]+.75*b[1])])
   outline=smooth
  for side in [-1,1]:
   cx=side*.044
   # Molded continuous skirt is a hollow shell behind its inset lens, not floating rings.
   v=[];f=[];n=len(outline)
   for depth,scale in [(-.032,1),(-.020,1.05),(.003,1.22),(.013,1.23),(.013,1.08),(.002,1.08),(-.024,.91)]:
    for xx,zz in outline:v.append((cx+xx*scale,depth,.072+zz*scale))
   for j in range(6):
    for i in range(n):a=j*n+i;b=j*n+(i+1)%n;f.append((a,b,b+n,a+n))
   # Close the front annular wall, preserving the hollow face/lens opening.
   for i in range(n):f.append((6*n+i,6*n+(i+1)%n,(i+1)%n,i))
   skirt=mesh('Continuous flexible face skirt',v,f,'Charcoal rubber',True)
   lensv=[(cx+xx*.91,-.031,.072+zz*.91) for xx,zz in outline]
   lens=mesh('Inset optical lens',lensv,[tuple(range(n-1,-1,-1))],'Mask optical glass')
   mod=lens.modifiers.new('Glass thickness','SOLIDIFY');mod.thickness=.002
   import bpy
   bpy.context.view_layer.objects.active=lens;bpy.ops.object.modifier_apply(modifier=mod.name)
   tube('Lens retaining lip',[(cx+xx,-.034,.072+zz) for xx,zz in outline]+[(cx+outline[0][0],-.034,.072+outline[0][1])],.003,'Dark alloy')
  # Nose pocket is a joined sculpted rubber saddle between both skirts.
  verts=[(-.018,-.025,.080),(.018,-.025,.080),(-.023,.008,.075),(.023,.008,.075),(-.016,-.055,.033),(.016,-.055,.033),(-.018,.009,.027),(.018,.009,.027)]
  nose=mesh('Joined molded nose saddle',verts,[(0,1,5,4),(0,4,6,2),(1,3,7,5),(4,5,7,6),(2,6,7,3),(0,2,3,1)],'Charcoal rubber',True)
  mod=nose.modifiers.new('Soft molded nose corners','BEVEL');mod.width=.004;mod.segments=3;bpy.context.view_layer.objects.active=nose;bpy.ops.object.modifier_apply(modifier=mod.name)
  tube('Flexible bridge',[(-.017,-.029,.092),(0,-.032,.095),(.017,-.029,.092)],.006,'Charcoal rubber')
  buckles={}
  for side in [-1,1]:
   buckle=box('Seated strap adjuster',(side*.086,0,.073),(.016,.018,.022),'Charcoal rubber',.003);buckles[side]=buckle
  # Broad ribbon head strap follows a smooth half-ellipse and joins both adjusters.
  points=[(.091*math.cos(a),.12*math.sin(a),.073) for a in [math.pi*i/40 for i in range(41)]]
  v=[];f=[]
  for x,y,z in points:v.extend([(x,y,z-.011),(x,y,z+.011)])
  for i in range(40):f.append((2*i,2*i+1,2*i+3,2*i+2))
  o=mesh('Continuous flexible head strap',v,f,'Charcoal rubber',True);mod=o.modifiers.new('Web thickness','SOLIDIFY');mod.thickness=.002
  bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=mod.name)
  contacts([('Right strap meets adjuster',points[0],buckles[1],.006),('Left strap meets adjuster',points[-1],buckles[-1],.006)])
 def breathing():
  begin('breathing_equipment')
  tank=lathe('Smooth painted cylinder shell',[(.015,.038),(.025,.060),(.050,.071),(.085,.072),(.420,.072),(.459,.066),(.483,.049),(.502,.027)],'Tank painted alloy',sides=48)
  lathe('Protective bottom boot',[(0,.063),(.012,.075),(.045,.076),(.055,.073)],'Charcoal rubber',sides=40)
  valve=cyl('Top valve exterior',(0,0,.521),.023,.038,'Dark alloy',vertices=24)
  cyl('Handwheel',(.032,0,.529),.017,.016,'Charcoal rubber','X',20,.002)
  back=box('Padded back carrier',(0,.079,.265),(.13,.025,.31),'Charcoal rubber',.009)
  for z in [.15,.35]:
   lathe('Flat retention webbing',[(z-.013,.073),(z+.013,.073),(z+.013,.076),(z-.013,.076)],'Canvas webbing',sides=40)
  for x in [-.046,.046]:
   ribbon('Connected shoulder webbing',curve([(x,.092,.395),(x,.155,.385),(x,.194,.315),(x,.186,.205),(x,.125,.135),(x,.092,.130)],10),.029,'Charcoal rubber')
   box('Harness adjustment buckle',(x,.125,.150),(.038,.012,.030),'Dark alloy',.003)
  hosepoints=curve([(0,-.020,.526),(-.075,-.046,.534),(-.14,-.085,.490),(-.16,-.16,.410),(-.12,-.23,.350),(-.045,-.23,.350)],10)
  tube('Flexible curved breathing hose',hosepoints,.009,'Charcoal rubber')
  housing=cyl('Mouthpiece exterior',(-.035,-.23,.350),.027,.035,'Dark alloy','Y',32,.003)
  box('Soft mouthpiece',(-.035,-.254,.350),(.045,.025,.018),'Charcoal rubber',.005)
  api['curved_label'](.0724,.265,.057,.075)
  contacts([('Hose enters top fitting',hosepoints[0],valve,.012),('Hose seated at mouthpiece',hosepoints[-1],housing,.020),('Harness top seated',(-.046,.092,.395),back,.012)])
  api['root']['note']='Original external game prop only. No functioning gas system or certified protective properties.'
 return {'climbing_footwear':boots,'dive_mask':mask,'breathing_equipment':breathing}
