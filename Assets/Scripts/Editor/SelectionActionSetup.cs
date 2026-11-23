// 역할: 열려 있는 InGame 씬에 삭제 아이콘(SelectionActionView)을 만들고 InGameUIController에 연결한다.
// 의존: InGameUIController·SelectionActionView·RunPanelView(UI), Canvas, TextMeshPro
// 비고: 메뉴 PIONEER/UI/Setup Selection Actions를 한 번 실행하면 된다. 이미 만들어져 있으면 연결만 다시 맞춘다.
using Pioneer.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class SelectionActionSetup
{
    private const string MenuPath = "PIONEER/UI/Setup Selection Actions";

    [MenuItem(MenuPath)]
    private static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Selection Actions", "플레이 모드를 끈 상태에서 실행하세요.", "확인");
            return;
        }

        InGameUIController controller = Object.FindObjectOfType<InGameUIController>(true);
        if (controller == null)
        {
            EditorUtility.DisplayDialog("Selection Actions",
                "열려 있는 씬에서 InGameUIController를 찾지 못했습니다. InGame 씬을 연 뒤 다시 실행하세요.", "확인");
            return;
        }

        SelectionActionView view = Object.FindObjectOfType<SelectionActionView>(true);
        bool created = view == null;
        if (created) view = Create(controller);
        if (view == null) return;

        Link(controller, view);
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        Selection.activeGameObject = view.gameObject;
        EditorGUIUtility.PingObject(view.gameObject);
        Debug.Log(created
            ? "[SelectionActionSetup] 삭제 아이콘을 만들고 InGameUIController에 연결했습니다. 씬을 저장(Ctrl+S)하세요."
            : "[SelectionActionSetup] 이미 있는 삭제 아이콘을 InGameUIController에 다시 연결했습니다. 씬을 저장(Ctrl+S)하세요.");
    }

    // Canvas 전체를 덮는 컨테이너와 삭제 버튼을 만든다
    private static SelectionActionView Create(InGameUIController controller)
    {
        Canvas canvas = FindCanvas(controller);
        if (canvas == null)
        {
            EditorUtility.DisplayDialog("Selection Actions", "씬에서 Canvas를 찾지 못했습니다.", "확인");
            return null;
        }

        GameObject container = new GameObject("SelectionActions", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(container, "Create SelectionActions");
        RectTransform containerRect = (RectTransform)container.transform;
        containerRect.SetParent(canvas.transform, false);
        Stretch(containerRect);
        SelectionActionView view = container.AddComponent<SelectionActionView>();

        GameObject buttonObject = new GameObject("DeleteButton", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform buttonRect = (RectTransform)buttonObject.transform;
        buttonRect.SetParent(containerRect, false);
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.pivot = new Vector2(1f, 0.5f);
        buttonRect.sizeDelta = new Vector2(80f, 80f);

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        image.type = Image.Type.Sliced;
        image.color = new Color32(0xe8, 0x70, 0x40, 0xff);
        buttonObject.GetComponent<Button>().targetGraphic = image;

        GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform labelRect = (RectTransform)labelObject.transform;
        labelRect.SetParent(buttonRect, false);
        Stretch(labelRect);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.text = "X";
        label.fontSize = 40f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;

        return view;
    }

    // RunPanelView가 있는 Canvas를 우선 쓰고, 없으면 씬의 첫 최상위 Canvas를 쓴다
    private static Canvas FindCanvas(InGameUIController controller)
    {
        RunPanelView runPanel = Object.FindObjectOfType<RunPanelView>(true);
        if (runPanel != null)
        {
            Canvas canvas = runPanel.GetComponentInParent<Canvas>(true);
            if (canvas != null) return canvas.rootCanvas;
        }

        Canvas own = controller.GetComponentInParent<Canvas>(true);
        if (own != null) return own.rootCanvas;

        foreach (Canvas canvas in Object.FindObjectsOfType<Canvas>(true))
        {
            if (canvas.isRootCanvas) return canvas;
        }
        return null;
    }

    // View의 Area·UI Camera·Delete Button과 컨트롤러의 View 칸을 채운다
    private static void Link(InGameUIController controller, SelectionActionView view)
    {
        Button button = view.GetComponentInChildren<Button>(true);

        SerializedObject viewObject = new SerializedObject(view);
        viewObject.FindProperty("_deleteButton").objectReferenceValue = button;
        viewObject.ApplyModifiedProperties();

        SerializedObject controllerObject = new SerializedObject(controller);
        controllerObject.FindProperty("_selectionActionView").objectReferenceValue = view;
        controllerObject.ApplyModifiedProperties();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
