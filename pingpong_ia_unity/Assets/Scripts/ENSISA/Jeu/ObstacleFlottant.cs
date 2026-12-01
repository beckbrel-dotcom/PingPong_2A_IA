using UnityEngine;

namespace PingPongIA
{
    /// <summary>
    /// Un obstacle : une sphère lumineuse qui flotte au-dessus du filet et
    /// dévie la balle. C'est la règle ajoutée pour compliquer le jeu : les
    /// IA ne peuvent pas la prévoir, elles doivent réagir à la déviation.
    /// </summary>
    public class ObstacleFlottant : MonoBehaviour
    {
        public float rayon = 0.075f;
        public Vector3 centre;
        public float amplitudeY = 0.13f;
        public float amplitudeZ = 0.22f;
        public float periode = 3.2f;
        public float phase;

        private Material _materiau;
        private Color _couleur = new Color(0.75f, 0.35f, 1f);
        private float _eclat;

        private void Start()
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * rayon * 2f;
            _materiau = FabriqueMateriau.CreerLueur(_couleur, 2.2f);
            sphere.GetComponent<MeshRenderer>().sharedMaterial = _materiau;
        }

        /// <summary>La balle vient de toucher l'obstacle : il s'illumine.</summary>
        public void Toucher()
        {
            _eclat = 1f;
        }

        private void Update()
        {
            float a = (Time.time / periode + phase) * Mathf.PI * 2f;
            transform.position = centre + new Vector3(0f, Mathf.Sin(a) * amplitudeY, Mathf.Cos(a * 0.5f) * amplitudeZ);

            if (_materiau != null)
            {
                _eclat = Mathf.MoveTowards(_eclat, 0f, Time.deltaTime * 2.5f);
                FabriqueMateriau.RegleLueur(_materiau, _couleur, 2.2f + _eclat * 6f);
            }
        }
    }
}
