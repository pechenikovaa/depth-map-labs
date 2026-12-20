import bpy, os, xml.etree.ElementTree as ET
from bpy_extras.io_utils import ImportHelper

def import_amf(path):
    vertices, faces = [], []
    for _, node in ET.iterparse(path, events=('end',)):
        if node.tag == 'vertex':
            vertices.append(tuple(float(node.findtext('coordinates/'+k)) for k in 'xyz'))
            node.clear()
        elif node.tag == 'triangle':
            faces.append(tuple(int(node.findtext(k)) for k in ('v1','v2','v3')))
            node.clear()
    if not vertices or not faces or any(min(f)<0 or max(f)>=len(vertices) for f in faces):
        raise ValueError('Некорректная сетка')
    mesh=bpy.data.meshes.new('AMF 14')
    mesh.from_pydata(vertices,[],faces)
    mesh.update()
    obj=bpy.data.objects.new('DepthMap 14',mesh)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
    bpy.context.view_layer.update()
    return obj

class ReadAMF(bpy.types.Operator,ImportHelper):
    bl_idname="import_mesh.depth_amf"
    bl_label="Открыть AMF из ЛР3"
    filename_ext=".amf"
    def execute(self, context):
        import_amf(self.filepath)
        return {'FINISHED'}

if __name__=='__main__' and not bpy.app.background:
    bpy.utils.register_class(ReadAMF)
    bpy.ops.import_mesh.depth_amf('INVOKE_DEFAULT')

