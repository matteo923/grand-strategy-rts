// T-S2-06 : entrées d'une image pour la caméra RTS, déjà lues par RtsCameraRig (aucune dépendance à UnityEngine ici).
namespace Game.Presentation.Cameras
{
    /// <summary>Entrées d'une image. Souris en pixels, origine en bas à gauche (convention d'Unity).</summary>
    public struct RtsCameraInput
    {
        /// <summary>Axe clavier latéral, -1 (gauche) à 1 (droite), relatif au cap.</summary>
        public float MoveX;

        /// <summary>Axe clavier avant, -1 (arrière) à 1 (avant), relatif au cap.</summary>
        public float MoveZ;

        /// <summary>Crans de molette ; positif = rapprocher.</summary>
        public float Zoom;

        /// <summary>Rotation au clavier, -1 à 1 ; positif = sens horaire vu du dessus.</summary>
        public float Rotate;

        /// <summary>Déplacement horizontal de la souris (pixels) bouton du milieu enfoncé.</summary>
        public float RotateDragPixels;

        public float MouseX;
        public float MouseY;
        public int ScreenWidth;
        public int ScreenHeight;

        /// <summary>Faux si la fenêtre n'a pas le focus ou si la souris en est sortie : pas de défilement au bord.</summary>
        public bool MouseInWindow;

        /// <summary>Option du joueur : défilement au bord de l'écran.</summary>
        public bool EdgeScroll;
    }
}
