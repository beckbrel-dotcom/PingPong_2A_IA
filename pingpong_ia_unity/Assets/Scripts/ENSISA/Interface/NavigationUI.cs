using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PingPongIA
{
    /// <summary>Entoure d'un cadre lumineux le bouton sélectionné au clavier ou à la manette.</summary>
    public class SurbrillanceSelection : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        private Image _cadre;

        private void Awake()
        {
            _cadre = OutilsUI.CreerPanneau("CadreSelection", transform, new Color(1f, 0.9f, 0.45f, 1f), false);
            _cadre.sprite = OutilsUI.SpriteCadre();
            _cadre.type = Image.Type.Sliced;
            RectTransform rt = _cadre.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-7f, -7f);
            rt.offsetMax = new Vector2(7f, 7f);
            _cadre.enabled = false;
        }

        private void OnDisable()
        {
            if (_cadre != null) _cadre.enabled = false;
        }

        private void Update()
        {
            // Le cadre « respire » pour qu'on le repère tout de suite.
            if (_cadre != null && _cadre.enabled)
            {
                Color c = _cadre.color;
                c.a = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 6f);
                _cadre.color = c;
            }
        }

        public void OnSelect(BaseEventData e) { if (_cadre != null) _cadre.enabled = true; }
        public void OnDeselect(BaseEventData e) { if (_cadre != null) _cadre.enabled = false; }
    }

    /// <summary>Sur une ligne de réglage : gauche et droite changent la valeur.</summary>
    public class ReglageClavier : MonoBehaviour, IMoveHandler
    {
        public UnityEngine.Events.UnityAction moins, plus;

        public void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left && moins != null) moins();
            else if (e.moveDir == MoveDirection.Right && plus != null) plus();
        }
    }

    /// <summary>Marque le bouton sélectionné d'office quand son écran s'ouvre.</summary>
    public class SelectionParDefaut : MonoBehaviour
    {
        /// <summary>Délai avant de pouvoir être choisi (évite de valider par mégarde en plein jeu).</summary>
        public float delai;
        public float Ouverture { get; private set; }

        private void OnEnable()
        {
            Ouverture = Time.unscaledTime;
        }
    }

    /// <summary>
    /// Garde toujours un bouton sélectionné quand un menu est ouvert, pour
    /// que les flèches du clavier, Entrée, et la manette (stick, croix, A,
    /// B) suffisent à tout faire, sans souris.
    /// </summary>
    public class GardeSelection : MonoBehaviour
    {
        private void Update()
        {
            EventSystem es = EventSystem.current;
            if (es == null) return;
            GameObject actuel = es.currentSelectedGameObject;
            if (actuel != null && actuel.activeInHierarchy) return;

            // Le bouton par défaut de l'écran ouvert le plus au premier plan.
            SelectionParDefaut choix = null;
            int ordre = int.MinValue;
            foreach (SelectionParDefaut s in FindObjectsOfType<SelectionParDefaut>())
            {
                if (!s.isActiveAndEnabled || Time.unscaledTime - s.Ouverture < s.delai) continue;
                Canvas c = s.GetComponentInParent<Canvas>();
                if (c == null || !c.enabled) continue;
                int o = c.rootCanvas.sortingOrder;
                if (o > ordre || (o == ordre && choix != null && s.Ouverture > choix.Ouverture))
                {
                    ordre = o;
                    choix = s;
                }
            }
            es.SetSelectedGameObject(choix != null ? choix.gameObject : null);
        }
    }
}
