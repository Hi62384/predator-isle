extends RefCounted
## At very short segment lengths, conserve radial volume while merging adjacent
## cross-section peaks that would otherwise become disconnected-looking discs.
var profiles:Dictionary
var adjacency:Dictionary
const BINS=40
func _init():
 profiles=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/profile_support.json'))
 adjacency=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/regions/curve_adjacency.json'))
func apply(source:PackedVector3Array,height:float)->PackedVector3Array:
 var strength=clampf((.85-height)/.30,0.,1.)
 if strength<=0:return source
 var result=source.duplicate()
 for key in profiles:
  var rows:Array=profiles[key];var means=PackedFloat64Array();var counts=PackedFloat64Array();means.resize(BINS);counts.resize(BINS)
  for row in rows:
   var i=int(row[0]);var center=Vector3(row[2],row[3],row[4]);var axis=Vector3(row[5],row[6],row[7]);var radial=source[i]-center;radial-=axis*radial.dot(axis)
   var bin_=clampi(int(float(row[1])*(BINS-1)),0,BINS-1);means[bin_]+=radial.length()*float(row[8]);counts[bin_]+=float(row[8])
  for i in BINS:
   if counts[i]>0:means[i]/=counts[i]
  # Surface edge loops leave empty axial bins. Fill those continuously before
  # evaluating per-vertex ratios; zero-radius gaps would create artificial rings.
  for i in BINS:
   if counts[i]>0:continue
   var left=i-1;var right=i+1
   while left>=0 and counts[left]<=0:left-=1
   while right<BINS and counts[right]<=0:right+=1
   if left>=0 and right<BINS:means[i]=lerpf(means[left],means[right],float(i-left)/float(right-left))
   elif left>=0:means[i]=means[left]
   elif right<BINS:means[i]=means[right]
  var smooth=PackedFloat64Array();smooth.resize(BINS);var sigma=2.+(2. if key=='torso' else 12.)*strength
  for i in BINS:
   var total=0.
   for j in BINS:
    if counts[j]<=0:continue
    var weight=exp(-.5*pow((i-j)/sigma,2.));smooth[i]+=means[j]*weight;total+=weight
   smooth[i]/=maxf(total,.000001)
  var old_volume=0.;var new_volume=0.
  for i in BINS:old_volume+=means[i]*means[i]*counts[i];new_volume+=smooth[i]*smooth[i]*counts[i]
  var gain=sqrt(old_volume/maxf(new_volume,.000001))
  for row in rows:
   var i=int(row[0]);var coordinate=clampf(float(row[1])*(BINS-1),0.,BINS-1.);var bin_=int(coordinate);var next=mini(bin_+1,BINS-1);var fraction=coordinate-bin_
   var old_radius=lerpf(means[bin_],means[next],fraction);var target_radius=lerpf(smooth[bin_],smooth[next],fraction)*gain
   if old_radius<.003:continue
   var ratio=clampf(target_radius/old_radius,.5,2.5)
   var center=Vector3(row[2],row[3],row[4]);var axis=Vector3(row[5],row[6],row[7]);var radial=source[i]-center;radial-=axis*radial.dot(axis)
   result[i]+=radial*(ratio-1.)*float(row[8])*strength
 var delta=PackedVector3Array();delta.resize(source.size())
 for i in source.size():delta[i]=result[i]-source[i]
 for iteration in 20:
  var next=delta.duplicate()
  for i in source.size():
   var start=int(adjacency.indptr[i]);var end=int(adjacency.indptr[i+1])
   if end>start:
    var mean=Vector3.ZERO
    for j in range(start,end):mean+=delta[int(adjacency.indices[j])]
    next[i]=delta[i]*.3+mean*.7/float(end-start)
  delta=next
 for i in source.size():result[i]=source[i]+delta[i]
 return result
