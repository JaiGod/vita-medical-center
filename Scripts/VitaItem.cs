// VITA Medical Center: a tool the player can pick up and use (gauze, tourniquet, auto-injector, AED pads).
using UnityEngine;

namespace Vita
{
    // A thing the player can pick up (gloves, tourniquet, time marker ...). Remembers where it lives on the cart.
    public class VitaItem : MonoBehaviour
    {
        public string kind = "Other";      // Gloves, Tourniquet, TimeMarker, Other
        public bool held, used;
        Transform _homeParent; Vector3 _homePos; Quaternion _homeRot;

        void Awake() { _homeParent = transform.parent; _homePos = transform.localPosition; _homeRot = transform.localRotation; }

        public void ReturnHome()
        {
            if (used) return;
            transform.SetParent(_homeParent, true);
            transform.localPosition = _homePos; transform.localRotation = _homeRot;
        }

        public void ResetItem()
        {
            used = false; held = false;
            var g = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (g) g.enabled = true;
            var c = GetComponent<Collider>(); if (c) c.enabled = true;
            ReturnHome();
        }
    }
}
