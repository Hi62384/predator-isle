extends RefCounted
## Cancellation belongs to the background job, never to the displayed buffers.
var mutex:=Mutex.new()
var generation:int=0

func cancel()->void:
 mutex.lock();generation+=1;mutex.unlock()

func ticket()->int:
 mutex.lock();var value=generation;mutex.unlock();return value

func is_cancelled(expected:int)->bool:
 return ticket()!=expected

func prepare(snapshot:Dictionary)->Dictionary:
 var job=snapshot.duplicate()
 job.cancelled=is_cancelled.bind(int(snapshot.cancel_ticket))
 var result=load('res://character_lab/scripts/sculpt/dense_refiner.gd').build(job)
 if job.cancelled.call():result={'cancelled':true}
 result.generation=snapshot.generation
 return result
