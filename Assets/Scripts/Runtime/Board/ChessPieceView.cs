using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using XRChess.Core;
using XRChess.Visuals;

namespace XRChess.BoardView
{
    [RequireComponent(typeof(Rigidbody))]
    public class ChessPieceView : XRGrabInteractable
    {
        public int SquareIndex { get; private set; }
        public Piece Piece { get; private set; }
        public Vector3 HomeLocalPosition { get; set; }

        public event System.Action<ChessPieceView> Grabbed;
        public event System.Action<ChessPieceView> Released;

        MeshFilter _filter;
        MeshRenderer _renderer;
        Rigidbody _rb;

        protected override void Awake()
        {
            base.Awake();
            _filter = gameObject.GetComponent<MeshFilter>();
            if (_filter == null) _filter = gameObject.AddComponent<MeshFilter>();
            _renderer = gameObject.GetComponent<MeshRenderer>();
            if (_renderer == null) _renderer = gameObject.AddComponent<MeshRenderer>();
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.useGravity = false;

            var col = gameObject.GetComponent<Collider>();
            if (col == null)
            {
                var capsule = gameObject.AddComponent<CapsuleCollider>();
                capsule.height = 0.08f;
                capsule.radius = 0.02f;
                capsule.center = new Vector3(0f, 0.04f, 0f);
            }

            movementType = MovementType.Instantaneous;
            throwOnDetach = false;
            selectEntered.AddListener(OnSelectEntered);
            selectExited.AddListener(OnSelectExited);
        }

        protected override void OnDestroy()
        {
            selectEntered.RemoveListener(OnSelectEntered);
            selectExited.RemoveListener(OnSelectExited);
            base.OnDestroy();
        }

        void OnSelectEntered(SelectEnterEventArgs args) => Grabbed?.Invoke(this);
        void OnSelectExited(SelectExitEventArgs args) => Released?.Invoke(this);

        public void Setup(Piece piece, int square, Mesh mesh, float scale)
        {
            Piece = piece;
            SquareIndex = square;
            _filter.sharedMesh = mesh;
            _renderer.sharedMaterial = ChessMaterials.ForPiece(piece.Color);
            transform.localScale = Vector3.one * scale;
            gameObject.name = $"{piece.Color}_{piece.Type}_{Square.ToAlgebraic(square)}";
        }

        public void SetSquare(int square, Vector3 localPos)
        {
            SquareIndex = square;
            HomeLocalPosition = localPos;
            transform.localPosition = localPos;
            transform.localRotation = Quaternion.identity;
        }

        public void SetCheckGlow(bool on)
        {
            if (_renderer == null) return;
            if (on)
            {
                _renderer.material.EnableKeyword("_EMISSION");
                if (_renderer.material.HasProperty("_EmissionColor"))
                    _renderer.material.SetColor("_EmissionColor", ChessMaterials.CheckGlow * 2f);
            }
            else
            {
                // Restore shared material to keep instancing.
                _renderer.sharedMaterial = ChessMaterials.ForPiece(Piece.Color);
            }
        }

        public void PlayCaptureFade()
        {
            // Simple disable; animation controller can tween opacity later.
            gameObject.SetActive(false);
        }
    }
}
