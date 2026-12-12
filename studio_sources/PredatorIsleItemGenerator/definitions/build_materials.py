"""Compatibility entry point: the canonical material builder now lives in tools/."""
import runpy,pathlib
runpy.run_path(str(pathlib.Path(__file__).resolve().parents[1]/'tools/build_materials.py'),run_name='__main__')
