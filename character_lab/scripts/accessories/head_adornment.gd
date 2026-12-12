extends RefCounted
## Fitted fabric panels/layered wraps and metal diadem constructions.
const C=preload('res://character_lab/scripts/accessories/components.gd')
const R=preload('res://character_lab/scripts/accessories/rings.gd')
static func contact_grid(fit:Dictionary)->Array:
 if fit.has('head_adornment_grid'):return fit.head_adornment_grid
 var grid=[];var origin:Vector3=fit.center;origin.y=float(fit.eye_y)+.02
 var h=maxf(.05,float(fit.hair_top)-origin.y+.002);var body_query=fit.get('visible_query',fit.query);var hair_query=load('res://character_lab/scripts/accessories/hair_ornament.gd').hair_query(fit)
 for j in 25:
  var theta=float(j)/24.*PI*.5;var row=[]
  for i in 65:
   var a=TAU*i/64.;var fallback=origin+Vector3(cos(a)*float(fit.hair_rx)*cos(theta),sin(theta)*h,sin(a)*float(fit.hair_rz)*cos(theta));var direction=(fallback-origin).normalized();var point=fallback;var distance_=-1.
   for query in [body_query,hair_query]:
    var hit:Dictionary=query.intersect_segment(origin+direction*.5,origin)
    if not hit.is_empty():
     var value=(hit.position-origin).dot(direction)
     if value>distance_:point=hit.position;distance_=value
   row.append(point)
  grid.append(row)
 fit.head_adornment_grid=grid;return grid
static func contact(fit:Dictionary,a:float,t:float,offset:float)->Vector3:
 # Cached skin/hair envelope. Shape-only edits interpolate this retained grid;
 # head/hair revisions replace the fit snapshot and rebuild its grid once.
 var grid=contact_grid(fit);var u=fposmod(a,TAU)/TAU*64.;var v=clampf(t,0.,1.)*24.;var i=mini(63,int(u));var j=mini(23,int(v));var fx=u-i;var fy=v-j
 var point:Vector3=grid[j][i].lerp(grid[j][i+1],fx).lerp(grid[j+1][i].lerp(grid[j+1][i+1],fx),fy)
 var theta=clampf(t,0.,1.)*PI*.5;var normal=Vector3(cos(a)*cos(theta),sin(theta),sin(a)*cos(theta)).normalized()
 return point+normal*offset
static func build(item:Dictionary,fit:Dictionary,parts:Array=[])->Dictionary:
 return build_wrap(item,fit,parts) if item.family=='Head wrap' else crown(item,fit,parts)
static func build_wrap(item:Dictionary,fit:Dictionary,parts:Array)->Dictionary:
 var p:Dictionary=item.parameters;var bone=int(fit.head_binding);var detail=int(item.detail);var cols=[40,64,80][detail];var bands=[12,18,24][detail];var groups={'Fabric':[],'Bands':[],'Knot':[],'Tails':[],'Trim':[]};var h=maxf(.05,float(fit.hair_top)-float(fit.eye_y)-.02);var clearance=float(p.clearance)*.001;var thick=float(p.cloth_thickness)*.001;var fold=float(p.fold_depth)*.001;var angle=deg_to_rad(float(p.knot_angle));var type_=str(p.construction)
 if type_!='Headband' and (parts.is_empty() or 'Fabric' in parts):
  var rows=[]
  var start_t=clampf((1.-float(p.coverage))*.6+(.16 if type_=='Turban' else .13)-float(p.wrap_width)*.001/(h*PI)-absf(float(p.fold_direction))*.12,0.,.85)
  for j in bands+1:
   var t=lerpf(start_t,1.,float(j)/bands);var row=[]
   for i in cols+1:
    var a=TAU*i/cols;var pleat=fold*sin(a*(2. if type_=='Durag' else 9.)+t*float(p.fold_direction)*5.)*sin(t*PI)*.45
    row.append(contact(fit,a,t,clearance+thick+pleat+fold*.45))
   rows.append(row)
  # Angle runs counter-clockwise in XZ while rows rise: outward shell order.
  groups.Fabric.append(C.shell_grid(rows,thick,bone))
 var count=int(p.layers) if type_=='Turban' else 1;var edge_paths=[]
 for layer in count:
  var rows=[]
  for j in 7:
   var row=[];var across=float(j)/6.-.5
   for i in cols+1:
    var a=TAU*i/cols;var layer_t=float(layer)/maxi(count-1,1);var center_t=(1.-float(p.coverage))*.6+(.16+layer_t*.54*float(p.coverage) if type_=='Turban' else .13)
    var diagonal=sin(a-angle)*float(p.fold_direction)*.12*(1. if layer%2==0 else -1.)
    var width_t=float(p.wrap_width)*.001/(h*PI*.5);var t=clampf(center_t+diagonal+across*width_t,0.,.96)
    var pleat=sin((across+.5)*PI)*fold+sin(a*5.+across*3.)*fold*.18
    row.append(contact(fit,a,t,clearance+thick*(2.+layer)+pleat))
   rows.append(row)
  if parts.is_empty() or 'Bands' in parts:groups.Bands.append(C.shell_grid(rows,thick,bone))
  edge_paths.append(rows[0]);edge_paths.append(rows[-1])
 if type_=='Durag':
  var seam=[]
  for j in range(25):seam.append(contact(fit,PI*.5,float(j)/24.,clearance+thick+fold*.9+.0005))
  for j in range(23,-1,-1):seam.append(contact(fit,-PI*.5,float(j)/24.,clearance+thick+fold*.9+.0005))
  edge_paths.append(seam)
 if p.edge_trim and (parts.is_empty() or 'Trim' in parts):
  for path in edge_paths:groups.Trim.append(C.sweep(PackedVector3Array(path),float(p.edge_width)*.0005,bone,'Round',0))
 var knot=contact(fit,angle,.12,clearance+thick*count+.005);var outward=Vector3(cos(angle),0,sin(angle));var tangent=Vector3(-sin(angle),0,cos(angle));var size_=float(p.knot_size)*.001
 if p.knot and (parts.is_empty() or 'Knot' in parts):
  for sign_ in [-1.,1.]:
   var rows=[]
   for j in 5:
    var row=[]
    for i in 25:
     var u=float(i)/24.;var a=TAU*u;var broad=(float(j)/4.-.5)*size_*.36
     row.append(knot+tangent*(sign_*(1.-cos(a))*size_*.42)+Vector3.UP*(sin(a)*size_*.26+broad)+outward*(sin(a)*size_*.12+sin(float(j)/4.*PI)*size_*.12))
    rows.append(row)
   groups.Knot.append(C.shell_grid(rows,thick,bone))
  groups.Knot.append(C.ellipsoid(knot+outward*size_*.12,Vector3(size_*.16,size_*.25,size_*.16),bone,detail))
 if p.tails and (parts.is_empty() or 'Tails' in parts):
  for sign_ in ([0.] if type_=='Durag' else [-1.,1.]):
   var rows=[];var length_=float(p.tail_length)*.001;var width=float(p.tail_width)*(.002 if type_=='Durag' else .001)
   for j in 5:
    var row=[]
    for i in 25:
     var t=float(i)/24.;var u=float(j)/4.-.5;var spread=tan(deg_to_rad(float(p.tail_spread)))*length_*t*.5
     var taper=1.-smoothstep(.78,1.,t)*.65;var drift=sign_*(size_*.12+spread)+u*width*taper+(spread*sin(t*PI)*.25 if type_=='Durag' else 0.)
     var point=knot+tangent*drift-Vector3.UP*length_*t+outward*(.008+sin(t*PI)*.022+sin(t*PI*3.+u*4.)*fold)
     row.append(point)
    rows.append(row)
   groups.Tails.append(C.shell_grid(rows,thick,bone,false,false))
 for part in groups:
  for i in groups[part].size():groups[part][i]=C.physical_uv(groups[part][i])
 return finish(groups,parts)
static func crown(item:Dictionary,fit:Dictionary,parts:Array)->Dictionary:
 var p:Dictionary=item.parameters;var bone=int(fit.head_binding);var detail=int(item.detail);var steps=[48,72,96][detail];var groups={'Band':[],'Crest':[],'Trim':[],'Jewels':[]};var full=p.construction=='Crown';var begin=0. if full else PI*.5-PI*float(p.arc_coverage)*.5;var span=TAU if full else PI*float(p.arc_coverage);var base_y=float(fit.eye_y)+float(p.fit_height)*.001;var h=float(p.band_height)*.001;var clearance=float(p.clearance)*.001;var thick=float(p.metal_thickness)*.001;var rows=[];var upper=PackedVector3Array();var lower=PackedVector3Array();var top=PackedVector3Array()
 for j in 2:
  var row=[]
  for i in steps+1:
   var a=begin+span*i/steps;var point=Vector3(fit.center.x+cos(a)*(float(fit.hair_rx)+clearance+thick),base_y+h*j,fit.center.z+sin(a)*(float(fit.hair_rz)+clearance+thick));row.append(point)
  rows.append(row)
 lower=PackedVector3Array(rows[0]);upper=PackedVector3Array(rows[1])
 if parts.is_empty() or 'Band' in parts:groups.Band.append(C.shell_grid(rows,thick,bone))
 for i in steps+1:
  var t=float(i)/steps;var shape=pow(.5+.5*cos(TAU*t*int(p.peak_count)),float(p.peak_roundness));var edge=1. if full else pow(maxf(0.,sin(t*PI)),.7);top.append(upper[i]+Vector3.UP*float(p.peak_height)*.001*shape*edge)
 if p.crest and (parts.is_empty() or 'Crest' in parts):groups.Crest.append(C.shell_grid([Array(upper),Array(top)],thick,bone))
 if p.trim and (parts.is_empty() or 'Trim' in parts):
  for path in [lower,top if p.crest else upper]:groups.Trim.append(C.sweep(path,float(p.trim_thickness)*.0005,bone,'Round',detail))
 if p.jewels and (parts.is_empty() or 'Jewels' in parts):
  for i in int(p.jewel_count):
   var t=float(i)/float(p.jewel_count) if full else float(i+1)/float(p.jewel_count+1);var a=begin+span*t;var center=lower[mini(steps,int(t*steps))]+Vector3.UP*h*.5;var normal=Vector3(cos(a),0,sin(a));var basis=Basis(Vector3.UP.cross(normal),Vector3.UP,normal);var size_=float(p.jewel_size)*.0005
   groups.Jewels.append(R._transform(C.ellipsoid(Vector3.ZERO,Vector3(size_,size_*(1.4 if p.jewel_shape=='Oval' else 1.),size_*.5),bone,detail if p.jewel_shape=='Cabochon' else 0),Transform3D(basis,center+normal*size_*.35)))
 return finish(groups,parts)
static func finish(groups:Dictionary,parts:Array)->Dictionary:
 var out={}
 for key in groups:
  if parts.is_empty() or key in parts:out[key]=C.merge(groups[key]) if not groups[key].is_empty() else null
 return out
