using UnityEngine;

namespace AccessMaze
{
    [RequireComponent(typeof(TextMesh))]
    public sealed class WorldLabel : MonoBehaviour
    {
        public string Caption;

        private void Awake()
        {
            Font font = ProjectTypography.LoadPrimaryFont();
            TextMesh text = GetComponent<TextMesh>();
            text.font = font;
            text.text = Caption;
            GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

    }
}
