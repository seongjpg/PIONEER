// 역할: 지금 맵의 MapArt(MapAsset 모델 + 테마 재질)로 배치 오브젝트를 게임 카메라 각도로 찍어, 서랍 아이콘과 배치 미리보기용 스프라이트를 만든다.
// 의존: MapArt·MapAsset·MapTheme·BreakableWallVisual(Art), MapRoot·PlacementSlot·PlaceableTile·BreakableWallObject(Objects), Camera
// 비고: 맵을 불러올 때 한 번 찍는다. 씬 조명을 그대로 쓰도록 맵에서 멀리 떨어진 곳에 모델만 잠깐 만들어 찍고 바로 지운다 (GridObject 프리팹은 만들지 않는다).
//       모델 배치 규칙은 MapArt.ApplyVisual을 따른다. 배경은 검정·흰색으로 두 번 찍어 차이로 투명도를 구한다.
//       스프라이트의 Pivot은 오브젝트 원점(칸 중앙), Pixels Per Unit은 월드 크기에 맞춰서, 미리보기를 카메라 쪽으로 세우면 실제 모델과 겹친다.
using System.Collections.Generic;
using Pioneer.Objects;
using UnityEngine;

namespace Pioneer.UI
{
    // 맵별 모델 아이콘 모음
    public sealed class ModelIconCache
    {
        private const int IconSize = 256;
        // 모델 둘레 여백 (아이콘 한 변 대비)
        private const float Padding = 0.08f;
        // 찍는 자리 (맵과 메인 카메라 화면에서 충분히 먼 곳)
        private static readonly Vector3 CapturePosition = new Vector3(5000f, 5000f, 0f);

        private readonly Dictionary<PlaceableTile, Sprite> _icons = new Dictionary<PlaceableTile, Sprite>();
        private readonly List<Object> _owned = new List<Object>();

        // 찍어 둔 아이콘을 찾는다
        public bool TryGet(PlaceableTile tile, out Sprite sprite)
        {
            sprite = null;
            return tile != null && _icons.TryGetValue(tile, out sprite) && sprite != null;
        }

        // 새 맵의 슬롯 타일을 모두 다시 찍는다. MapArt나 모델 연결이 없는 타일은 비워 둔다 (기존 아이콘을 쓴다)
        public void Rebuild(MapRoot map, IReadOnlyList<PlacementSlot> slots, Camera view)
        {
            Clear();
            if (map == null || slots == null || view == null) return;
            MapArt art = map.GetComponent<MapArt>();
            MapAsset asset = art != null ? art.Asset : null;
            if (asset == null) return;

            var cameraObject = new GameObject("ModelIconCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.cullingMask = view.cullingMask;
            camera.allowHDR = false;
            RenderTexture target = RenderTexture.GetTemporary(IconSize, IconSize, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Default, 4);
            camera.targetTexture = target;
            camera.aspect = 1f;

            try
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    PlaceableTile tile = slots[i].Tile;
                    if (tile == null || _icons.ContainsKey(tile)) continue;
                    Sprite sprite = Capture(asset, art.Theme, tile, map.transform, camera, view.transform.rotation, target);
                    if (sprite != null) _icons[tile] = sprite;
                }
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(cameraObject);
            }
        }

        // 만든 텍스처와 스프라이트를 지운다
        public void Clear()
        {
            foreach (Object item in _owned)
            {
                if (item != null) Object.Destroy(item);
            }
            _owned.Clear();
            _icons.Clear();
        }

        // 타일 하나의 모델을 만들어 찍고 스프라이트로 돌려준다 (찍을 모델이 없으면 null)
        private Sprite Capture(MapAsset asset, MapTheme theme, PlaceableTile tile, Transform mapTransform, Camera camera,
            Quaternion rotation, RenderTexture target)
        {
            if (!asset.TryGetVisual(tile, out MapAsset.VisualBinding binding) || binding.Model == null) return null;

            var root = new GameObject("ModelIcon " + tile.name).transform;
            root.SetPositionAndRotation(CapturePosition, mapTransform.rotation);
            root.localScale = mapTransform.lossyScale;
            try
            {
                if (!BuildModel(root, tile, binding)) return null;
                if (theme != null) ApplyTheme(root, theme);
                if (!Frame(camera, root, rotation, out Vector2 pivot)) return null;

                Texture2D onBlack = Render(camera, target, Color.black);
                Texture2D onWhite = Render(camera, target, Color.white);
                Texture2D icon = ExtractAlpha(onBlack, onWhite);
                Object.Destroy(onBlack);
                Object.Destroy(onWhite);
                _owned.Add(icon);

                // 사진 한 변이 월드 (orthographicSize × 2)이므로, 이 값이면 스프라이트 1배 크기가 실제 모델 크기와 같다
                float pixelsPerUnit = IconSize / (camera.orthographicSize * 2f);
                Sprite sprite = Sprite.Create(icon, new Rect(0f, 0f, IconSize, IconSize), pivot, pixelsPerUnit);
                sprite.name = tile.name + " (Model Icon)";
                _owned.Add(sprite);
                return sprite;
            }
            finally
            {
                // 같은 프레임의 다음 사진과 메인 화면에 섞이지 않게 바로 끈다
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
        }

        // MapArt.ApplyVisual처럼 모델을 붙인다 (부모 경로, 위치·회전 보정, 부품 선택, 벽 내구 단계, 재질 교체)
        private static bool BuildModel(Transform root, PlaceableTile tile, MapAsset.VisualBinding binding)
        {
            Transform parent = root;
            if (!string.IsNullOrEmpty(binding.ModelParentPath))
            {
                // 프리팹 안 부모 칸의 자세를 빈 오브젝트로 옮겨 둔다
                Transform prefabRoot = tile.ObjectPrefab != null ? tile.ObjectPrefab.transform : null;
                Transform path = prefabRoot != null ? prefabRoot.Find(binding.ModelParentPath) : null;
                if (path == null) return false;
                parent = new GameObject(binding.ModelParentPath).transform;
                parent.SetParent(root, false);
                parent.localPosition = prefabRoot.InverseTransformPoint(path.position);
                parent.localRotation = Quaternion.Inverse(prefabRoot.rotation) * path.rotation;
            }

            Transform model = Object.Instantiate(binding.Model, parent, false);
            model.localPosition += binding.ModelOffset;
            Vector3 angles = binding.ModelEulerOffset;
            model.localRotation = Quaternion.AngleAxis(angles.z, Vector3.forward) * Quaternion.Euler(angles.x, angles.y, 0f) * model.localRotation;

            if (tile.ObjectPrefab is BreakableWallObject wall && binding.ModelPart == "Durability_3")
            {
                BreakableWallVisual.Bind(model, wall.RemainingHits)?.Show(wall.RemainingHits);
            }
            else if (!string.IsNullOrEmpty(binding.ModelPart))
            {
                ShowPart(model, binding);
            }

            MapAsset.MaterialOverride material = binding.ModelMaterial;
            if (material.Material != null)
            {
                Transform part = string.IsNullOrEmpty(material.RendererPath) ? model : model.Find(material.RendererPath);
                Renderer renderer = part != null ? part.GetComponent<Renderer>() : null;
                if (renderer != null && material.Slot >= 0 && material.Slot < renderer.sharedMaterials.Length)
                {
                    Material[] materials = renderer.sharedMaterials;
                    materials[material.Slot] = material.Material;
                    renderer.sharedMaterials = materials;
                }
            }
            return true;
        }

        // 고른 부품(꺼진 상태 모양)만 보이고 나머지는 숨긴다
        private static void ShowPart(Transform model, MapAsset.VisualBinding binding)
        {
            Transform off = model.Find(binding.ModelPart);
            if (off == null) return;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                bool omitted = !string.IsNullOrEmpty(binding.OmittedModelPrefix)
                    && renderer.name.StartsWith(binding.OmittedModelPrefix, System.StringComparison.Ordinal);
                if (!renderer.transform.IsChildOf(off) || omitted) renderer.forceRenderingOff = true;
            }
            off.gameObject.SetActive(true);
            // 레이저가 벽에 닿을 때만 켜지는 불꽃은 끈다
            Transform sparks = off.Find("Wall Sparks");
            if (sparks != null) sparks.gameObject.SetActive(false);
        }

        // 맵 테마의 재질 바꾸기를 적용한다 (MapArt.Apply와 같은 규칙)
        private static void ApplyTheme(Transform root, MapTheme theme)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material resolved = theme.Resolve(materials[i]);
                    if (resolved == materials[i]) continue;
                    materials[i] = resolved;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        // 보이는 그림 전체가 정사각형에 들어오게 카메라를 맞추고, 오브젝트 원점이 찍히는 자리(0~1)를 구한다
        private static bool Frame(Camera camera, Transform root, Quaternion rotation, out Vector2 pivot)
        {
            pivot = new Vector2(0.5f, 0.5f);
            bool any = false;
            Bounds bounds = default;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!renderer.enabled || renderer.forceRenderingOff || renderer is ParticleSystemRenderer) continue;
                if (!any) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                any = true;
            }
            if (!any) return false;

            Quaternion toCamera = Quaternion.Inverse(rotation);
            float halfWidth = 0f, halfHeight = 0f, halfDepth = 0f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 local = toCamera * (corner - bounds.center);
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(local.x));
                halfHeight = Mathf.Max(halfHeight, Mathf.Abs(local.y));
                halfDepth = Mathf.Max(halfDepth, Mathf.Abs(local.z));
            }

            float size = Mathf.Max(halfWidth, halfHeight, 0.01f) * (1f + Padding * 2f);
            float distance = halfDepth + 5f;
            camera.orthographicSize = size;
            camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * distance, rotation);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = distance + halfDepth + 5f;

            Vector3 origin = toCamera * (root.position - bounds.center);
            pivot = new Vector2(0.5f + origin.x / (2f * size), 0.5f + origin.y / (2f * size));
            return true;
        }

        // 배경색 하나로 찍어 읽어 온다
        private static Texture2D Render(Camera camera, RenderTexture target, Color background)
        {
            camera.backgroundColor = background;
            camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0f, 0f, IconSize, IconSize), 0, 0, false);
            texture.Apply(false);
            RenderTexture.active = previous;
            return texture;
        }

        // 검정·흰 배경 사진의 차이로 투명도를 구하고, 색은 검정 배경 사진을 투명도로 나눠 되살린다.
        // 배경끼리의 차이(모서리 픽셀)를 기준으로 나눠, 색 보정이 들어가도 배경이 완전히 투명해지게 한다
        private static Texture2D ExtractAlpha(Texture2D onBlack, Texture2D onWhite)
        {
            Color[] black = onBlack.GetPixels();
            Color[] white = onWhite.GetPixels();
            float reference = Difference(white[0], black[0]);
            if (reference < 0.01f) reference = 1f;

            var result = new Color[black.Length];
            for (int i = 0; i < black.Length; i++)
            {
                float alpha = Mathf.Clamp01(1f - Difference(white[i], black[i]) / reference);
                result[i] = alpha <= 0.002f
                    ? new Color(0f, 0f, 0f, 0f)
                    : new Color(Mathf.Clamp01(black[i].r / alpha), Mathf.Clamp01(black[i].g / alpha), Mathf.Clamp01(black[i].b / alpha), alpha);
            }
            var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(result);
            texture.Apply(false, true);
            return texture;
        }

        // 두 색의 밝기 차이 (RGB 평균)
        private static float Difference(Color a, Color b)
        {
            return ((a.r - b.r) + (a.g - b.g) + (a.b - b.b)) / 3f;
        }
    }
}
