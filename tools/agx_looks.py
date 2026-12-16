# Makes the AgX look tables the plugin bakes from, out of Blender's own colour management.
#
#   blender -b --factory-startup --python tools/agx_looks.py -- <out dir> [size] [--reference <count>]
#
# One file a look, <out dir>/AgX_<Look>.bytes: size^3 colours, red fastest then green then blue, three
# little-endian half floats each, after a 4-byte size. A colour of the table is what Blender's display
# gets for one scene colour, as linear light:
#
#   in    the table's coordinate is the scene's linear Rec.709 colour in LogC, as PPv2 looks a LUT up
#         (LinearToLogC in its Colors.hlsl) - coordinate j / (size - 1) on each axis;
#   out   Blender's AgX view with the look, for the sRGB display, read back from a 16-bit PNG that
#         Blender itself wrote (image.save_render, so it is the picture a Blender user sees), and
#         taken out of the sRGB encoding again. The game writes linear light to an sRGB target, which
#         puts that encoding back: the pixel on screen is Blender's.
#
# unity/PPSBundle/Assets/Editor/BuildBundle.cs turns the files into the Texture3D assets of
# agx.unity3d. They are committed; this script is how to make them again.
#
# --reference <count> also writes reference.bin: <count> random scene colours and what Blender made of
# each (six float32 a colour), for checking a table against Blender between its texels.
import bpy, sys, os, tempfile
import numpy as np

args = sys.argv[sys.argv.index('--') + 1:]
out_dir = args[0]
size = int(args[1]) if len(args) > 1 and not args[1].startswith('--') else 33
reference = int(args[args.index('--reference') + 1]) if '--reference' in args else 0
os.makedirs(out_dir, exist_ok=True)

# The plugin's names and Blender's.
LOOKS = [('Base Contrast', 'None'), ('Punchy', 'AgX - Punchy'), ('Medium High Contrast', 'AgX - Medium High Contrast'),
         ('Medium Low Contrast', 'AgX - Medium Low Contrast'), ('High Contrast', 'AgX - High Contrast'),
         ('Low Contrast', 'AgX - Low Contrast'), ('Very High Contrast', 'AgX - Very High Contrast'),
         ('Very Low Contrast', 'AgX - Very Low Contrast'), ('Greyscale', 'AgX - Greyscale')]

scene = bpy.context.scene
scene.display_settings.display_device = 'sRGB'
view = scene.view_settings
view.view_transform = 'AgX'
view.exposure = 0.0
view.gamma = 1.0
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGB'
scene.render.image_settings.color_depth = '16'
tmp = os.path.join(tempfile.gettempdir(), 'hs2pp_agx_table.png')


def logc_to_linear(x):
    # PPv2's LogCToLinear; what lies below black in LogC is black.
    return np.maximum((np.power(10.0, (x - 0.386036) / 0.244161) - 0.047996) / 5.555556, 0.0)


def srgb_to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, np.power((c + 0.055) / 1.055, 2.4))


def through_blender(colours, look):
    """colours: (n, 3) scene-linear Rec.709. Returns (n, 3) linear display light."""
    n = colours.shape[0]
    width = 1024
    height = (n + width - 1) // width
    image = bpy.data.images.new('hs2pp_in', width, height, alpha=False, float_buffer=True)
    names = [c.identifier for c in type(image.colorspace_settings).bl_rna.properties['name'].enum_items]
    image.colorspace_settings.name = 'Linear Rec.709' if 'Linear Rec.709' in names else 'Linear'
    px = np.zeros((width * height, 4), np.float32)
    px[:n, :3] = colours
    px[:, 3] = 1.0
    image.pixels.foreach_set(px.ravel())
    view.look = look
    image.save_render(tmp, scene=scene)
    bpy.data.images.remove(image)
    back = bpy.data.images.load(tmp, check_existing=False)
    back.colorspace_settings.name = 'Non-Color'
    got = np.zeros(width * height * 4, np.float32)
    back.pixels.foreach_get(got)
    bpy.data.images.remove(back)
    return srgb_to_linear(got.reshape(-1, 4)[:n, :3].astype(np.float64))


axis = logc_to_linear(np.arange(size) / (size - 1.0))
b, g, r = np.meshgrid(axis, axis, axis, indexing='ij')          # red fastest
grid = np.stack([r.ravel(), g.ravel(), b.ravel()], axis=1)

for name, look in LOOKS:
    table = through_blender(grid, look)
    path = os.path.join(out_dir, 'AgX_' + name + '.bytes')
    with open(path, 'wb') as f:
        f.write(np.int32(size).tobytes())
        f.write(table.astype(np.float16).tobytes())
    print('wrote', path, 'grey mid', table[(size // 2) * (size * size + size + 1)])

if reference:
    rng = np.random.default_rng(1)
    level = 0.18 * np.power(2.0, rng.uniform(-9.0, 6.0, reference))       # the chart's range and beyond
    mix = rng.uniform(0.0, 1.0, (reference, 3)) ** rng.choice([0.5, 1.0, 3.0], (reference, 1))
    colours = level[:, None] * mix / np.maximum(mix.max(axis=1, keepdims=True), 1e-6)
    result = through_blender(colours, 'None')
    np.hstack([colours, result]).astype(np.float32).tofile(os.path.join(out_dir, 'reference.bin'))
    print('wrote reference.bin', reference)
