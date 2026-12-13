extends RefCounted
## Conservative conforming LODs on the existing subdivided vertex buffer.
## No source/sculpt data is removed. Runs during background refinement, not dabs.
static func _triangles(a:int,b:int,c:int,ab:int,bc:int,ca:int,mask:int)->PackedInt32Array:
 match mask:
  0:return PackedInt32Array([a,b,c])
  1:return PackedInt32Array([a,ab,c,ab,b,c])
  2:return PackedInt32Array([b,bc,a,bc,c,a])
  4:return PackedInt32Array([c,ca,b,ca,a,b])
  3:return PackedInt32Array([a,ab,c,ab,bc,c,ab,b,bc])
  6:return PackedInt32Array([b,bc,a,bc,ca,a,bc,c,ca])
  5:return PackedInt32Array([c,ca,b,ca,ab,b,ca,a,ab])
 return PackedInt32Array([a,ab,ca,b,bc,ab,c,ca,bc,ab,bc,ca])
static func build(vertices:PackedVector3Array,indices:PackedInt32Array,normal_map:Array,canonical:PackedVector3Array,preserve_cut_boundary:bool=false)->Dictionary:
 if indices.size()%12!=0:return {}
 var faces=[];var edges={}
 var cut_band=_cut_boundary_band(indices,normal_map) if preserve_cut_boundary else {}
 for i in range(0,indices.size(),12):
  var a=int(indices[i]);var b=int(indices[i+3]);var c=int(indices[i+6]);var ab=int(indices[i+1]);var bc=int(indices[i+4]);var ca=int(indices[i+2])
  # The worker supplies complete groups from the known Loop subdivision layout.
  if indices[i+5]!=ab or indices[i+7]!=ca or indices[i+8]!=bc:return {}
  var ids=[a,b,c,ab,bc,ca];faces.append(ids)
  for edge in [[a,b,ab],[b,c,bc],[c,a,ca]]:
   var key=int(normal_map[edge[2]])
   if not edges.has(key):edges[key]={'count':0,'error':0.,'protected':false}
   var row:Dictionary=edges[key];row.count+=1
   row.error=maxf(float(row.error),vertices[edge[2]].distance_to((vertices[edge[0]]+vertices[edge[1]])*.5))
   for vi in edge:
    var p:Vector3=canonical[vi]
    if p.y>1.40 or absf(p.x)>.44 or p.y<.14:row.protected=true
 # Cut edges alone are insufficient: a neighboring coarse chord can still
 # protrude through a minimum-ease collar. Keep two exact exposed rings and
 # their conforming parent edge splits; no additional skin is hidden.
 if not cut_band.is_empty():
  for f in faces:
   var near_cut=false
   for index in f:near_cut=near_cut or cut_band.has(int(normal_map[index]))
   if near_cut:
    for edge in 3:edges[int(normal_map[f[edge+3]])].cut_band=true
 var lods={}
 for setting in [[1.,.006],[2.,.0035],[3.,.0015],[4.,.0005]]:
  var split={}
  for key in edges:
   var row:Dictionary=edges[key]
   if row.get('cut_band',false) or (row.protected and float(setting[0])>=3.) or int(row.count)!=2 or float(row.error)>float(setting[1]):split[key]=true
  var result=PackedInt32Array();var complete=false
  # Promote unstable coarse faces and their neighbors rather than accept folds.
  for pass_index in 4:
   result=PackedInt32Array();var promoted=false
   for f in faces:
    var mask=0
    for edge in 3:
     if split.has(int(normal_map[f[edge+3]])):mask|=1<<edge
    var triangles=_triangles(f[0],f[1],f[2],f[3],f[4],f[5],mask)
    var reference=(vertices[f[1]]-vertices[f[0]]).cross(vertices[f[2]]-vertices[f[0]])
    var safe=true
    if mask!=7 and reference.length_squared()>1.e-16:
     for j in range(0,triangles.size(),3):
      var normal=(vertices[triangles[j+1]]-vertices[triangles[j]]).cross(vertices[triangles[j+2]]-vertices[triangles[j]])
      if normal.length_squared()<1.e-18 or normal.normalized().dot(reference.normalized())<.25:safe=false;break
    if not safe:
     for edge in 3:split[int(normal_map[f[edge+3]])]=true
     promoted=true
    result.append_array(triangles)
   if not promoted:complete=true;break
  if complete and result.size()<indices.size():lods[float(setting[0])]=result
 var coarse=PackedInt32Array()
 for f in faces:
  var boundary_mask=0
  if preserve_cut_boundary:
   for edge in 3:
    var row:Dictionary=edges[int(normal_map[f[edge+3]])]
    if int(row.count)!=2 or row.get('cut_band',false):boundary_mask|=1<<edge
  # Clothing openings keep their exact fine boundary vertices; collapsing the
  # entire parent first would discard edge-midpoint anchors before locking.
  coarse.append_array(_triangles(f[0],f[1],f[2],f[3],f[4],f[5],boundary_mask))
 var simpler=_coarse_lods(vertices,coarse,cut_band)
 for level in simpler:lods[level]=simpler[level]
 return lods

static var coarse_cache:Dictionary={}
static var authored_checked=false
static var authored_cache={}
static func _coarse_lods(vertices:PackedVector3Array,indices:PackedInt32Array,locked_welds:Dictionary={})->Dictionary:
 var key=hash(indices) if locked_welds.is_empty() else hash([indices,locked_welds])
 if coarse_cache.has(key):return coarse_cache[key]
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');D.initialize()
 if not authored_checked:
  authored_checked=true
  if FileAccess.file_exists('res://character_lab/assets/anatomy/preview_lods.bin'):
   var stored=FileAccess.open('res://character_lab/assets/anatomy/preview_lods.bin',FileAccess.READ).get_var()
   if stored is Dictionary and stored.get('version',0)==1 and stored.get('stencil_sha256','')==FileAccess.get_sha256('res://character_lab/assets/anatomy/dense_stencils.json'):authored_cache=stored.get('entries',{})
 var entry:Dictionary=authored_cache.get(str(key),{}) if locked_welds.is_empty() else {}
 if not entry.is_empty() and entry.input==indices:coarse_cache[key]=entry.levels;return entry.levels
 var out=load('res://character_lab/scripts/sculpt/preview_topology.gd').build(vertices,indices,D.data.normal_map,locked_welds)
 if coarse_cache.size()>=8:coarse_cache.erase(coarse_cache.keys()[0])
 coarse_cache[key]=out;return out

static var cut_band_cache:Dictionary={}
static var canonical_open_edges:Dictionary={}
static var canonical_edges_ready=false
static func _edge_counts(indices:PackedInt32Array,normal_map:Array)->Dictionary:
 var edges={}
 for at in range(0,indices.size(),3):
  for corner in 3:
   var a=int(normal_map[indices[at+corner]]);var b=int(normal_map[indices[at+(corner+1)%3]])
   var edge=Vector2i(mini(a,b),maxi(a,b));edges[edge]=int(edges.get(edge,0))+1
 return edges
static func _cut_boundary_band(indices:PackedInt32Array,normal_map:Array)->Dictionary:
 var signature=hash(indices)
 if cut_band_cache.has(signature):return cut_band_cache[signature]
 if not canonical_edges_ready:
  var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');D.initialize()
  var original=_edge_counts(PackedInt32Array(D.data.indices),normal_map)
  for edge in original:
   if int(original[edge])==1:canonical_open_edges[edge]=true
  canonical_edges_ready=true
 var edges=_edge_counts(indices,normal_map);var neighbors={};var band={}
 for edge in edges:
  # Existing mouth/eye openings are not clothing-created cut boundaries.
  if int(edges[edge])==1 and not canonical_open_edges.has(edge):band[edge.x]=true;band[edge.y]=true
  if not neighbors.has(edge.x):neighbors[edge.x]={}
  if not neighbors.has(edge.y):neighbors[edge.y]={}
  neighbors[edge.x][edge.y]=true;neighbors[edge.y][edge.x]=true
 for ring in 2:
  var expanded=band.duplicate()
  for w in band:
   for neighbor in neighbors[w]:expanded[neighbor]=true
  band=expanded
 if cut_band_cache.size()>=8:cut_band_cache.erase(cut_band_cache.keys()[0])
 cut_band_cache[signature]=band;return band
