// Lanternwake - TextureStack
// The box Mistwood's stacked textures are saved in (made by Build Mistwood). Unity writes this project's assets as text, and
// 43 pictures as text are over 500 MB: saving them crashed Unity. This kind of file is always written in binary, half the size.
using UnityEngine;

[PreferBinarySerialization]
public class TextureStack : ScriptableObject
{
    public Texture2DArray pictures;
}
