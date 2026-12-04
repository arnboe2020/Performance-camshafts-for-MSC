using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

namespace PerformanceCamshafts
{
    /// <summary>
    /// Physical performance camshaft cloned from the original stock camshaft mesh and materials.
    /// When installed onto block(Clone), swaps roles with MSC's native camshaft(Clone) so MSC's
    /// real 2x 5mm bolts, camshaft gear trigger, timing chain, and engine checks work 100% natively.
    /// </summary>
    public sealed class CamshaftPart : MonoBehaviour
    {
        private const float SnapDistance = 0.28f;

        public CamshaftSpec Spec { get; private set; }
        public bool IsSwappedIntoEngine { get; private set; }

        private PerformanceCamshaftsMod _mod;
        private Rigidbody _rb;

        private string _pendingInteractionText;
        private bool _pendingAssemble;

        // Cached references to MSC's stock camshaft & engine mount
        private static GameObject _stockCam;
        private static Color[] _stockOriginalColors;
        private static PlayMakerFSM _stockCamDataFsm;
        private static Transform _engineBlockTransform;
        private static Transform _triggerCamshaft;
        private static PlayMakerFSM _triggerCamFsm;
        private static Vector3 _mountLocalPos;
        private static Quaternion _mountLocalRot;
        private static bool _mountCached;

        private static FsmString _guiInteraction;
        private static FsmBool _guiAssemble;

        public static CamshaftPart Spawn(
            CamshaftSpec spec,
            Vector3 position,
            Quaternion rotation,
            PerformanceCamshaftsMod mod)
        {
            EnsureStockReferences();

            GameObject go = new GameObject(spec.PartId);
            go.transform.position = position;
            go.transform.rotation = rotation;
            go.tag = "PART";

            int partsLayer = LayerMask.NameToLayer("Parts");
            go.layer = partsLayer >= 0 ? partsLayer : 19;

            if (_stockCam != null)
            {
                CloneVisualsFromStock(_stockCam, go, spec.TintColor);
            }
            else
            {
                CreateFallbackVisual(go, spec.TintColor);
            }

            MeshFilter mf = go.GetComponent<MeshFilter>();
            BoxCollider col = go.AddComponent<BoxCollider>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                col.center = b.center;
                col.size = b.size;
            }
            else
            {
                col.size = new Vector3(0.12f, 0.12f, 0.48f);
            }

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 3.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            CamshaftPart part = go.AddComponent<CamshaftPart>();
            part.Initialize(spec, mod, rb);
            return part;
        }

        /// <summary>
        /// Spawns a non-functional visual stock camshaft prop so the shelf keeps showing the removed stock cam
        /// while the real camshaft(Clone) is tinted and functioning as the Stage 1/Stage 2 cam in the engine.
        /// </summary>
        public static GameObject SpawnStockVisualDummy(Vector3 position, Quaternion rotation)
        {
            EnsureStockReferences();

            GameObject dummy = new GameObject("camshaft_stock_dummy");
            dummy.transform.position = position;
            dummy.transform.rotation = rotation;
            dummy.tag = "PART";

            int partsLayer = LayerMask.NameToLayer("Parts");
            dummy.layer = partsLayer >= 0 ? partsLayer : 19;

            if (_stockCam != null)
            {
                Color baseColor = (_stockOriginalColors != null && _stockOriginalColors.Length > 0)
                    ? _stockOriginalColors[0]
                    : Color.white;
                CloneVisualsFromStock(_stockCam, dummy, baseColor);
            }
            else
            {
                CreateFallbackVisual(dummy, Color.gray);
            }

            MeshFilter mf = dummy.GetComponent<MeshFilter>();
            BoxCollider col = dummy.AddComponent<BoxCollider>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                col.center = b.center;
                col.size = b.size;
            }
            else
            {
                col.size = new Vector3(0.12f, 0.12f, 0.48f);
            }

            Rigidbody rb = dummy.AddComponent<Rigidbody>();
            rb.mass = 3.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            return dummy;
        }

        public static void CloneVisualsFromStock(GameObject stockCam, GameObject target, Color tintColor)
        {
            if (stockCam == null || target == null) return;

            MeshFilter stockMf = stockCam.GetComponentInChildren<MeshFilter>();
            MeshRenderer stockMr = stockCam.GetComponentInChildren<MeshRenderer>();
            if (stockMf == null || stockMr == null)
            {
                CreateFallbackVisual(target, tintColor);
                return;
            }

            MeshFilter mf = target.AddComponent<MeshFilter>();
            mf.sharedMesh = stockMf.sharedMesh;

            MeshRenderer mr = target.AddComponent<MeshRenderer>();
            Material[] clonedMats = new Material[stockMr.sharedMaterials.Length];
            for (int i = 0; i < clonedMats.Length; i++)
            {
                Material m = new Material(stockMr.sharedMaterials[i]);
                m.color = tintColor;
                clonedMats[i] = m;
            }
            mr.sharedMaterials = clonedMats;
        }

        private static void CreateFallbackVisual(GameObject target, Color tintColor)
        {
            GameObject prim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            MeshFilter mf = target.AddComponent<MeshFilter>();
            mf.sharedMesh = prim.GetComponent<MeshFilter>().sharedMesh;

            MeshRenderer mr = target.AddComponent<MeshRenderer>();
            mr.material = new Material(prim.GetComponent<MeshRenderer>().sharedMaterial);
            mr.material.color = tintColor;

            target.transform.localScale = new Vector3(0.06f, 0.22f, 0.06f);
            Object.Destroy(prim);
        }

        public static GameObject FindStockCamshaft()
        {
            EnsureStockReferences();
            return _stockCam;
        }

        public static bool IsStockCamInstalled()
        {
            EnsureStockReferences();
            if (_stockCam == null || _engineBlockTransform == null) return false;
            if (_stockCam.transform.parent == _engineBlockTransform) return true;

            if (_stockCamDataFsm != null)
            {
                FsmBool installedVar = _stockCamDataFsm.FsmVariables.FindFsmBool("Installed");
                if (installedVar != null && installedVar.Value) return true;
            }
            return false;
        }

        public static bool IsStockCamBolted()
        {
            EnsureStockReferences();
            if (!IsStockCamInstalled()) return false;

            if (_stockCamDataFsm != null)
            {
                FsmBool boltedVar = _stockCamDataFsm.FsmVariables.FindFsmBool("Bolted");
                if (boltedVar != null) return boltedVar.Value;
            }
            return false;
        }

        public static void ApplyTintToStockCam(Color tintColor)
        {
            EnsureStockReferences();
            if (_stockCam == null) return;

            MeshRenderer mr = _stockCam.GetComponentInChildren<MeshRenderer>();
            if (mr == null) return;

            Material[] mats = mr.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null) mats[i].color = tintColor;
            }
        }

        public static void RestoreStockCamTint()
        {
            EnsureStockReferences();
            if (_stockCam == null || _stockOriginalColors == null) return;

            MeshRenderer mr = _stockCam.GetComponentInChildren<MeshRenderer>();
            if (mr == null) return;

            Material[] mats = mr.materials;
            for (int i = 0; i < mats.Length && i < _stockOriginalColors.Length; i++)
            {
                if (mats[i] != null) mats[i].color = _stockOriginalColors[i];
            }
        }

        public static void MoveStockCamTo(Vector3 pos, Quaternion rot)
        {
            EnsureStockReferences();
            if (_stockCam == null) return;

            _stockCam.transform.SetParent(null, true);
            _stockCam.transform.position = pos;
            _stockCam.transform.rotation = rot;

            Rigidbody rb = _stockCam.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        private void Initialize(CamshaftSpec spec, PerformanceCamshaftsMod mod, Rigidbody rb)
        {
            Spec = spec;
            _mod = mod;
            _rb = rb;

            if (_guiInteraction == null && PlayMakerGlobals.Instance != null)
            {
                _guiInteraction = PlayMakerGlobals.Instance.Variables.FindFsmString("GUIinteraction");
                _guiAssemble = PlayMakerGlobals.Instance.Variables.FindFsmBool("GUIassemble");
            }
        }

        public void SetSwappedInstalledState(bool swappedIn)
        {
            IsSwappedIntoEngine = swappedIn;
            gameObject.SetActive(!swappedIn);
        }

        private void Update()
        {
            _pendingInteractionText = null;
            _pendingAssemble = false;

            if (IsSwappedIntoEngine) return;

            EnsureStockReferences();
            if (!_mountCached || _engineBlockTransform == null)
            {
                return;
            }

            if (!IsHeldByPlayer())
            {
                return;
            }

            // Cannot install if a camshaft is already mounted in the engine
            if (_mod.ActiveSwappedStage != CamshaftStage.Stock || IsStockCamInstalled())
            {
                return;
            }

            Vector3 mountWorldPos = _triggerCamshaft != null
                ? _triggerCamshaft.position
                : _engineBlockTransform.TransformPoint(_mountLocalPos);

            float dist = Vector3.Distance(transform.position, mountWorldPos);
            if (dist <= SnapDistance)
            {
                _pendingAssemble = true;
                _pendingInteractionText = Spec.DisplayName;

                if (Input.GetMouseButtonDown(0))
                {
                    SwapIntoEngine();
                }
            }
        }

        private void LateUpdate()
        {
            if (_pendingAssemble && _guiAssemble != null)
            {
                _guiAssemble.Value = true;
            }
            if (_pendingInteractionText != null && _guiInteraction != null)
            {
                _guiInteraction.Value = _pendingInteractionText;
            }
        }

        private bool IsHeldByPlayer()
        {
            return transform.parent != null && transform.parent != _engineBlockTransform;
        }

        /// <summary>
        /// Swaps the real stock camshaft(Clone) into block(Clone) via MSC's native trigger_camshaft FSM,
        /// tints it to this Stage's color, parks a visual stock dummy where camshaft(Clone) was,
        /// and hides this loose clone until uninstalled.
        /// </summary>
        private void SwapIntoEngine()
        {
            EnsureStockReferences();
            if (_stockCam == null || _engineBlockTransform == null) return;

            // Remember where stock cam was sitting before we swap it into the engine
            Vector3 stockOldPos = _stockCam.transform.position;
            Quaternion stockOldRot = _stockCam.transform.rotation;

            // Tint the real camshaft(Clone) to Stage 1 / Stage 2 color and trigger MSC's native mount
            ApplyTintToStockCam(Spec.TintColor);
            MountStockCamNatively();

            // Register active swap in the mod manager (spawns Stock Dummy on shelf and hides this part)
            _mod.ActivateSwappedCamshaft(this, stockOldPos, stockOldRot);

            _pendingAssemble = false;
            if (_guiAssemble != null) _guiAssemble.Value = false;
        }

        private static void MountStockCamNatively()
        {
            if (_stockCam == null || _engineBlockTransform == null) return;

            if (_triggerCamshaft != null)
            {
                _triggerCamshaft.gameObject.SetActive(true);
                _stockCam.transform.SetParent(null, true);
                _stockCam.transform.position = _triggerCamshaft.position;
                _stockCam.transform.rotation = _triggerCamshaft.rotation;
            }

            if (_triggerCamFsm != null)
            {
                // Ensure the trigger FSM targets _stockCam and execute its native mount transition
                _triggerCamFsm.SendEvent("TRIGGER ENTER");
                _triggerCamFsm.SendEvent("ASSEMBLE");
                _triggerCamFsm.SendEvent("FINISHED");

                // Try any matching assemble/mount event on the trigger FSM
                if (!IsStockCamInstalled())
                {
                    FsmEvent[] events = _triggerCamFsm.FsmEvents;
                    for (int i = 0; i < events.Length; i++)
                    {
                        string en = events[i].Name.ToLower();
                        if (en.Contains("assemble") || en.Contains("mount") || en.Contains("install"))
                        {
                            _triggerCamFsm.SendEvent(events[i].Name);
                        }
                    }
                }
            }

            // Guarantee native mount if PlayMakerFSM state name differed
            if (!IsStockCamInstalled())
            {
                Rigidbody stockRb = _stockCam.GetComponent<Rigidbody>();
                if (stockRb != null) Destroy(stockRb);

                _stockCam.transform.SetParent(_engineBlockTransform, false);
                _stockCam.transform.localPosition = _mountLocalPos;
                _stockCam.transform.localRotation = _mountLocalRot;

                if (_stockCamDataFsm != null)
                {
                    FsmBool installedVar = _stockCamDataFsm.FsmVariables.FindFsmBool("Installed");
                    if (installedVar != null) installedVar.Value = true;
                }

                if (_triggerCamshaft != null)
                {
                    _triggerCamshaft.gameObject.SetActive(false);
                }

                // Enable stock camshaft's Bolts & Removal children so MSC bolts work natively
                Transform[] children = _stockCam.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    if (children[i] != null && children[i].name.ToLower().Contains("bolt"))
                    {
                        children[i].gameObject.SetActive(true);
                    }
                }
            }

            MasterAudio.PlaySound3DAtTransformAndForget("CarBuilding", _stockCam.transform, 1f, null, 0f, "assemble");
        }

        private static void EnsureStockReferences()
        {
            if (_stockCam == null)
            {
                _stockCam = GameObject.Find("camshaft(Clone)");
                if (_stockCam == null)
                {
                    GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
                    for (int i = 0; i < allObjects.Length; i++)
                    {
                        GameObject candidate = allObjects[i];
                        if (candidate == null) continue;
                        string n = candidate.name.ToLower();
                        if ((n == "camshaft(clone)" || n.StartsWith("camshaft(")) &&
                            candidate.GetComponentInChildren<MeshFilter>() != null)
                        {
                            _stockCam = candidate;
                            break;
                        }
                    }
                }

                if (_stockCam != null && _stockOriginalColors == null)
                {
                    MeshRenderer mr = _stockCam.GetComponentInChildren<MeshRenderer>();
                    if (mr != null)
                    {
                        Material[] mats = mr.sharedMaterials;
                        _stockOriginalColors = new Color[mats.Length];
                        for (int i = 0; i < mats.Length; i++)
                        {
                            _stockOriginalColors[i] = mats[i] != null ? mats[i].color : Color.white;
                        }
                    }
                }
            }

            if (_stockCamDataFsm == null)
            {
                GameObject dbCam = GameObject.Find("Database/DatabaseMotor/Camshaft");
                if (dbCam != null)
                {
                    _stockCamDataFsm = dbCam.GetComponent<PlayMakerFSM>();
                }
            }

            if (!_mountCached)
            {
                GameObject block = GameObject.Find("block(Clone)");
                if (block != null)
                {
                    _engineBlockTransform = block.transform;

                    Transform[] blockChildren = block.GetComponentsInChildren<Transform>(true);
                    for (int i = 0; i < blockChildren.Length; i++)
                    {
                        Transform t = blockChildren[i];
                        if (t != null && t.name.ToLower().Contains("camshaft"))
                        {
                            _triggerCamshaft = t;
                            PlayMakerFSM[] fsms = t.GetComponents<PlayMakerFSM>();
                            for (int f = 0; f < fsms.Length; f++)
                            {
                                if (fsms[f].FsmName.ToLower().Contains("assembly") || _triggerCamFsm == null)
                                {
                                    _triggerCamFsm = fsms[f];
                                }
                            }
                            break;
                        }
                    }

                    if (_stockCam != null && _stockCam.transform.parent == _engineBlockTransform)
                    {
                        _mountLocalPos = _stockCam.transform.localPosition;
                        _mountLocalRot = _stockCam.transform.localRotation;
                    }
                    else if (_triggerCamshaft != null)
                    {
                        Transform pivot = _triggerCamshaft.Find("Pivot");
                        Transform targetRef = pivot != null ? pivot : _triggerCamshaft;
                        _mountLocalPos = block.transform.InverseTransformPoint(targetRef.position);
                        _mountLocalRot = Quaternion.Inverse(block.transform.rotation) * targetRef.rotation;
                    }
                    else
                    {
                        _mountLocalPos = new Vector3(0.0f, 0.085f, 0.015f);
                        _mountLocalRot = Quaternion.identity;
                    }

                    _mountCached = true;
                }
            }
        }
    }
}
