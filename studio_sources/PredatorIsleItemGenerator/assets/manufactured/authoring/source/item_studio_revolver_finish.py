"""Material-only review variant of native-reviewed revolver exterior geometry."""
from pathlib import Path
import hashlib
import item_studio_revolver_reference as medium
import item_studio_distinct_revolvers as distinct
import item_studio_ruger_frozen_geometry as ruger

def build_all(api,only=None):
    ids=('SmithWesson686','ColtPython','RugerSuperRedhawk','SnubNoseRevolver')
    records=[]
    for ident in ids:
        if only is not None and ident not in only:continue
        module=medium if ident=='SmithWesson686' else ruger if ident=='RugerSuperRedhawk' else distinct
        records+=module.build_all(api,only={ident})
    for key,target in [('satin_stainless',.42),('blued_polished',.43),('blued',.46)]:
        material=api.materials.get(key)
        if material is None:continue
        bs=material.node_tree.nodes.get('Principled BSDF')
        for link in list(material.node_tree.links):
            if link.to_node==bs and link.to_socket==bs.inputs['Roughness']:material.node_tree.links.remove(link)
        bs.inputs['Roughness'].default_value=target;material.roughness=target
        # Keep original alloy albedo, metalness and normal texture semantics.
    for record in records:
        record['material_review']='Uniform restrained satin/brushed roughness calibration, original albedo and alloy preserved; no geometry changes.'
        record['dependency_source_hashes']={Path(m.__file__).name:hashlib.sha256(Path(m.__file__).read_bytes()).hexdigest() for m in (medium,distinct,ruger)}
    return records
