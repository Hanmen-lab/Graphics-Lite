from pathlib import Path
root = Path(__file__).resolve().parents[2]
s = (root / 'src/HS2PostProcessing/Core/FileParam.cs').read_text(encoding='utf-8-sig')
start = s.index('    internal sealed class TextureSlot')
out = Path(__file__).parent / 'obj/TextureSlot.cs'
out.parent.mkdir(exist_ok=True)
out.write_text('using System; using System.IO; using UnityEngine; namespace HS2PostProcessing.Core {\n' + s[start:], encoding='utf-8')
