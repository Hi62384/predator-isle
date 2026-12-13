import tempfile,pathlib,shutil,json,subprocess,zipfile,hashlib
real=pathlib.Path(__file__).resolve().parents[1];r=pathlib.Path(tempfile.mkdtemp(prefix='item_packaging_fixture_'));(r/'tools').mkdir();shutil.copy2(real/'tools/package_release.py',r/'tools/package_release.py');(r/'build/Windows').mkdir(parents=True);(r/'build/Windows/PredatorIsleItemStudio.exe').write_bytes(b'MZ_TEST_FIXTURE_NOT_EXECUTABLE');(r/'reports').mkdir();(r/'reports/.gdignore').touch();(r/'reports/test.json').write_text('{}');(r/'README.md').write_text('fixture');(r/'QUICKSTART.txt').write_text('fixture');
paths=['assets/materials/photographic/provenance.json','assets/materials/photographic/provenance/curly_teddy_natural.json','assets/materials/STONE_SOURCE_PROVENANCE.json']
for name in paths:
 p=r/name;p.parent.mkdir(parents=True,exist_ok=True);p.write_text('{"license":"CC0"}')
(r/'gate.json').write_text(json.dumps({'release_schema':3,'package_authorized':True,'curated_artifacts':['reports/test.json']}));out=r.parent/(r.name+'_out');subprocess.run(['python',str(r/'tools/package_release.py'),'--gate',str(r/'gate.json'),'--output',str(out)],check=True,stdout=subprocess.DEVNULL)
zpath=out/'PredatorIsleItemStudio_Windows.zip'
with zipfile.ZipFile(zpath) as z:
 for name in paths+['MATERIAL_LICENSES.txt','QUICKSTART.txt']:assert name in z.namelist() and z.read(name)
 before=hashlib.sha256(zpath.read_bytes()).hexdigest()
subprocess.run(['python',str(r/'tools/package_release.py'),'--gate',str(r/'gate.json'),'--output',str(out),'--source-only'],check=True,stdout=subprocess.DEVNULL);assert before==hashlib.sha256(zpath.read_bytes()).hexdigest()
scene='assets/manufactured/authoring/output/individual/Test.blend'
sp=r/scene;sp.parent.mkdir(parents=True,exist_ok=True);sp.write_bytes(b'EXACT_OPTIONAL_SCENE_FIXTURE')
gate=json.loads((r/'gate.json').read_text());gate['curated_authoring_artifacts']=[scene];(r/'gate.json').write_text(json.dumps(gate))
subprocess.run(['python',str(r/'tools/package_release.py'),'--gate',str(r/'gate.json'),'--output',str(out),'--source-only','--split-authoring'],check=True,stdout=subprocess.DEVNULL)
assert before==hashlib.sha256(zpath.read_bytes()).hexdigest()
with zipfile.ZipFile(out/'Predator_Isle_Item_Studio_Source.zip') as z:
 assert 'PredatorIsleItemGenerator/'+scene not in z.namelist()
 assert 'PredatorIsleItemGenerator/RELEASE_FILE_MANIFEST.json' in z.namelist()
with zipfile.ZipFile(out/'Predator_Isle_Item_Studio_BlenderAuthoring.zip') as z:
 assert z.read('PredatorIsleItemGenerator/'+scene)==sp.read_bytes()
 assert 'PredatorIsleItemGenerator/AUTHORING_FILE_MANIFEST.json' in z.namelist()
 assert 'PredatorIsleItemGenerator/RELEASE_FILE_MANIFEST.json' not in z.namelist()
report={'passed':True,'split_authoring_preserves_exact_scene_and_core_manifest':True,'source_only_preserves_windows_zip':True,'normal_package_includes_provenance':paths,'fixture_only':True,'packager_sha256':hashlib.sha256((real/'tools/package_release.py').read_bytes()).hexdigest()};(real/'reports/revision/packaging_provenance_regression.json').write_text(json.dumps(report,indent=2)+'\n');print(report)
