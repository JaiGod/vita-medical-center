# Turns Logs/rec/r_####.jpg into an MP4 with Blender's video editor.  blender -b --factory-startup --python encode_rec.py -- <rec folder> <out.mp4>
import bpy, os, sys
d, out = sys.argv[sys.argv.index("--") + 1:][:2]; fs = sorted(f for f in os.listdir(d) if f.startswith("r_") and f.endswith(".jpg"))
sc = bpy.context.scene; sc.render.fps = 20; sc.frame_start = 1; sc.frame_end = len(fs); img = bpy.data.images.load(os.path.join(d, fs[0])); w, h = img.size
sc.render.resolution_x = w - w % 2; sc.render.resolution_y = h - h % 2; sc.render.resolution_percentage = 100
se = sc.sequence_editor_create(); strips = se.strips if hasattr(se, "strips") else se.sequences; st = strips.new_image("rec", os.path.join(d, fs[0]), 1, 1)
for f in fs[1:]: st.elements.append(f)
try: sc.render.image_settings.media_type = 'VIDEO'
except Exception: pass
sc.render.image_settings.file_format = 'FFMPEG'; sc.render.ffmpeg.format = 'MPEG4'; sc.render.ffmpeg.codec = 'H264'; sc.render.ffmpeg.constant_rate_factor = 'MEDIUM'; sc.render.ffmpeg.audio_codec = 'NONE'
sc.render.filepath = out; sc.render.use_file_extension = False; sc.view_settings.view_transform = 'Standard'
bpy.ops.render.render(animation=True); print("ENCODED", len(fs), os.path.exists(out))
