using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

namespace PerformanceCamshafts
{
    /// <summary>
    /// Registers Stage 1 and Stage 2 camshafts in MscModApi's Fleetari Shop when possible,
    /// and places purchased parts / fallback display tray onto an open spot on Fleetari's wooden counter.
    /// </summary>
    public sealed class FleetariCamShop : MonoBehaviour
    {
        private const float InteractDistance = 2.6f;

        private PerformanceCamshaftsMod _mod;
        private FsmFloat _playerMoney;
        private FsmString _guiInteraction;
        private FsmBool _guiUse;

        private GameObject _stage1Stand;
        private GameObject _stage2Stand;
        private Vector3 _spawnPoint;

        private string _pendingInteractionText;
        private bool _pendingGuiUse;
        private bool _standaloneTrayActive;

        public void Initialize(PerformanceCamshaftsMod mod)
        {
            _mod = mod;

            if (PlayMakerGlobals.Instance != null)
            {
                _playerMoney = PlayMakerGlobals.Instance.Variables.FindFsmFloat("PlayerMoney");
                _guiInteraction = PlayMakerGlobals.Instance.Variables.FindFsmString("GUIinteraction");
                _guiUse = PlayMakerGlobals.Instance.Variables.FindFsmBool("GUIuse");
            }

            Vector3 openCounterSpot = FindOpenFleetariCounterSpot();
            _spawnPoint = openCounterSpot + new Vector3(0f, 0.22f, 0f);

            if (MscModApiShopBridge.TryRegisterAll(_mod, _spawnPoint))
            {
                _standaloneTrayActive = false;
                return;
            }

            _standaloneTrayActive = true;
            BuildStandaloneCounterTray(openCounterSpot);
        }

        private void BuildStandaloneCounterTray(Vector3 counterSurfacePos)
        {
            GameObject tray = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tray.name = "PerformanceCamshafts_DisplayTray";
            tray.transform.SetParent(transform, true);
            tray.transform.position = counterSurfacePos + new Vector3(0f, 0.015f, 0f);
            tray.transform.localScale = new Vector3(0.56f, 0.025f, 0.30f);

            Renderer trayRenderer = tray.GetComponent<Renderer>();
            if (trayRenderer != null)
            {
                trayRenderer.material.color = new Color(0.16f, 0.17f, 0.19f, 1f);
            }

            _stage1Stand = CreateDisplayCam("Shop_CamshaftStage1", counterSurfacePos + new Vector3(-0.14f, 0.07f, 0f), CamshaftCatalog.Stage1);
            _stage2Stand = CreateDisplayCam("Shop_CamshaftStage2", counterSurfacePos + new Vector3(0.14f, 0.07f, 0f), CamshaftCatalog.Stage2);

            ModConsole.Log(string.Format("[PerformanceCamshafts] Open counter tray placed at {0}", counterSurfacePos));
        }

        /// <summary>
        /// Locates Fleetari's cash register/counter and probes candidate offsets to find an open flat counter surface
        /// (filtering out floor hits below counter height and avoiding register/phone overlaps).
        /// </summary>
        private static Vector3 FindOpenFleetariCounterSpot()
        {
            Transform anchor = null;
            GameObject repairShop = GameObject.Find("REPAIRSHOP");
            if (repairShop != null)
            {
                string[] keywords = new string[] { "cashregister", "cash_register", "register", "brochure", "telephone", "phone" };
                Transform[] children = repairShop.GetComponentsInChildren<Transform>(true);

                for (int k = 0; k < keywords.Length && anchor == null; k++)
                {
                    for (int i = 0; i < children.Length; i++)
                    {
                        if (children[i] != null && children[i].name.ToLower().Contains(keywords[k]))
                        {
                            anchor = children[i];
                            break;
                        }
                    }
                }
            }

            if (anchor == null)
            {
                return new Vector3(1553.2f, 5.75f, 738.0f);
            }

            float minCounterHeight = anchor.position.y - 0.35f;

            // Probe around the register/brochure along its local axes to find open counter wood
            Vector3[] localOffsets = new Vector3[]
            {
                new Vector3(0.55f, 0.45f, 0.0f),
                new Vector3(-0.55f, 0.45f, 0.0f),
                new Vector3(0.0f, 0.45f, 0.48f),
                new Vector3(0.0f, 0.45f, -0.48f),
                new Vector3(0.55f, 0.45f, -0.35f),
                new Vector3(-0.55f, 0.45f, -0.35f)
            };

            for (int i = 0; i < localOffsets.Length; i++)
            {
                Vector3 probeStart = anchor.TransformPoint(localOffsets[i]);
                Vector3 hitPoint;
                if (TryHitCounterSurface(probeStart, minCounterHeight, out hitPoint))
                {
                    return hitPoint;
                }
            }

            // World-space fallback probe if local axes are rotated atypically
            Vector3[] worldOffsets = new Vector3[]
            {
                new Vector3(0.0f, 0.45f, -0.55f),
                new Vector3(0.0f, 0.45f, 0.55f),
                new Vector3(-0.65f, 0.45f, 0.0f),
                new Vector3(0.65f, 0.45f, 0.0f)
            };

            for (int i = 0; i < worldOffsets.Length; i++)
            {
                Vector3 hitPoint;
                if (TryHitCounterSurface(anchor.position + worldOffsets[i], minCounterHeight, out hitPoint))
                {
                    return hitPoint;
                }
            }

            return new Vector3(anchor.position.x, anchor.position.y - 0.05f, anchor.position.z);
        }

        private static bool TryHitCounterSurface(Vector3 startPos, float minCounterY, out Vector3 surfacePoint)
        {
            RaycastHit[] hits = Physics.RaycastAll(startPos, Vector3.down, 1.0f);
            float bestDist = float.MaxValue;
            surfacePoint = Vector3.zero;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.isTrigger) continue;
                if (hits[i].point.y < minCounterY) continue; // Reject floor hits below the counter

                string hitName = col.gameObject.name.ToLower();
                if (hitName.Contains("register") || hitName.Contains("phone") || hitName.Contains("fleetari")) continue;

                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    surfacePoint = hits[i].point;
                    found = true;
                }
            }

            return found;
        }

        private GameObject CreateDisplayCam(string objName, Vector3 worldPos, CamshaftSpec spec)
        {
            GameObject stand = new GameObject(objName);
            stand.transform.SetParent(transform, true);
            stand.transform.position = worldPos;
            stand.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            GameObject stockCam = CamshaftPart.FindStockCamshaft();
            if (stockCam != null)
            {
                CamshaftPart.CloneVisualsFromStock(stockCam, stand, spec.TintColor);
            }
            else
            {
                GameObject prim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                MeshFilter mf = stand.AddComponent<MeshFilter>();
                mf.sharedMesh = prim.GetComponent<MeshFilter>().sharedMesh;
                MeshRenderer mr = stand.AddComponent<MeshRenderer>();
                mr.material = new Material(prim.GetComponent<MeshRenderer>().sharedMaterial);
                mr.material.color = spec.TintColor;
                stand.transform.localScale = new Vector3(0.07f, 0.20f, 0.07f);
                Object.Destroy(prim);
            }

            BoxCollider col = stand.AddComponent<BoxCollider>();
            MeshFilter standMf = stand.GetComponent<MeshFilter>();
            if (standMf != null && standMf.sharedMesh != null)
            {
                Bounds b = standMf.sharedMesh.bounds;
                col.center = b.center;
                col.size = b.size;
            }
            else
            {
                col.size = new Vector3(0.18f, 0.14f, 0.45f);
            }

            return stand;
        }

        private void Update()
        {
            if (!_standaloneTrayActive) return;

            _pendingInteractionText = null;
            _pendingGuiUse = false;

            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f));
            RaycastHit[] hits = Physics.RaycastAll(ray, InteractDistance);
            if (hits == null || hits.Length == 0)
            {
                return;
            }

            CamshaftSpec hoveredSpec = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.isTrigger) continue;
                if (hits[i].distance >= bestDist) continue;

                if (col.gameObject == _stage1Stand)
                {
                    bestDist = hits[i].distance;
                    hoveredSpec = CamshaftCatalog.Stage1;
                }
                else if (col.gameObject == _stage2Stand)
                {
                    bestDist = hits[i].distance;
                    hoveredSpec = CamshaftCatalog.Stage2;
                }
            }

            if (hoveredSpec == null)
            {
                return;
            }

            bool alreadyOwned = _mod.HasPurchasedCam(hoveredSpec.Stage);
            _pendingGuiUse = !alreadyOwned;
            _pendingInteractionText = alreadyOwned
                ? hoveredSpec.DisplayName + " (OWNED)"
                : string.Format("BUY {0} ({1:0} MK)", hoveredSpec.DisplayName, hoveredSpec.Price);

            if (!alreadyOwned && Input.GetMouseButtonDown(0))
            {
                TryPurchase(hoveredSpec);
            }
        }

        private void LateUpdate()
        {
            if (!_standaloneTrayActive) return;

            if (_pendingGuiUse && _guiUse != null)
            {
                _guiUse.Value = true;
            }
            if (_pendingInteractionText != null && _guiInteraction != null)
            {
                _guiInteraction.Value = _pendingInteractionText;
            }
        }

        private void TryPurchase(CamshaftSpec spec)
        {
            if (_playerMoney == null) return;

            if (_playerMoney.Value < spec.Price)
            {
                _pendingInteractionText = "NOT ENOUGH MONEY!";
                return;
            }

            _playerMoney.Value -= spec.Price;
            MasterAudio.PlaySound3DAtTransformAndForget("Store", transform, 1f, null, 0f, "cash_register");

            _mod.SpawnPurchasedCamshaft(spec.Stage, _spawnPoint, Quaternion.identity);
        }
    }
}
