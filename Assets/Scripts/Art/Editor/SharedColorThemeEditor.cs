using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SharedColorTheme))]
public sealed class SharedColorThemeEditor : Editor
{
    private const string Root = "Assets/Models/2026_11_11/";
    private const string Materials = Root + "Materials/";
    private const string ThemePath = "Assets/Settings/MapArt/SharedColorTheme.asset";
    private const string GradientPath = Root + "Background/Theme_Gradient.asset";
    private const string ColorProperty = "_Color";
    private const string TextureProperty = "_MainTex";
    private const string TintProperty = "_Tint";
    private const string UndoLabel = "Apply Shared Color Theme";

    [MenuItem("PIONEER/Map Art/Open Shared Color Theme")]
    private static void Open()
    {
        SharedColorTheme theme = LoadOrCreate();
        Selection.activeObject = theme;
        EditorGUIUtility.PingObject(theme);
    }

    public static SharedColorTheme LoadOrCreate()
    {
        var savedTheme = AssetDatabase.LoadAssetAtPath<SharedColorTheme>(ThemePath);
        if (savedTheme) return savedTheme;
        if (AssetDatabase.LoadMainAssetAtPath(ThemePath))
            throw new InvalidOperationException("The color theme path is already occupied: " + ThemePath);

        var theme = CreateInstance<SharedColorTheme>();
        theme.Floor = BindCurrentColor(theme, SharedColorTheme.Role.Floor, "Floor_v2.mat");
        theme.FloorEdge = BindCurrentColor(theme, SharedColorTheme.Role.FloorEdge, "Floor_Edge_v2.mat");
        theme.WallCap = BindCurrentColor(theme, SharedColorTheme.Role.WallCap, "Wall_Cap_v2.mat");
        theme.WallBody = BindCurrentColor(theme, SharedColorTheme.Role.WallBody, "Wall_Body_v2.mat");
        theme.ReflectorBody = BindCurrentColor(theme, SharedColorTheme.Role.ReflectorBody, "Reflector90_Body_v2.mat");
        theme.ReflectorTrack = BindCurrentColor(theme, SharedColorTheme.Role.ReflectorTrack, "Reflector90_Track_v2.mat");
        theme.ReflectorGuide = BindCurrentColor(theme, SharedColorTheme.Role.ReflectorGuide, "Reflector90_Guide_v2.mat");

        theme.BackgroundMaterial = LoadMaterial(Materials + "ApricotPlum.mat", TextureProperty);
        theme.BackgroundTexture = (Texture2D)theme.BackgroundMaterial.GetTexture(TextureProperty);
        if (theme.BackgroundTexture && theme.BackgroundTexture.isReadable)
        {
            var texture = theme.BackgroundTexture;
            theme.BackgroundTop = texture.GetPixel(texture.width / 2, texture.height - 1);
            theme.BackgroundBottom = texture.GetPixel(texture.width / 2, 0);
        }
        theme.MistMaterial = LoadMaterial(Materials + "Mist_Lavender.mat", TintProperty);
        theme.MistTint = theme.MistMaterial.GetColor(TintProperty);
        theme.RimMaterial = LoadMaterial(Materials + "MistWall.mat", TextureProperty);
        theme.RimFadeTexture = (Texture2D)theme.RimMaterial.GetTexture(TextureProperty);

        AssetDatabase.CreateAsset(theme, ThemePath);
        AssetDatabase.SaveAssetIfDirty(theme);
        return theme;
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Apply updates the shared AssetTest materials. All scenes that use these materials show the applied colors.", MessageType.Info);
        if (GUILayout.Button(UndoLabel))
            Apply((SharedColorTheme)target);
    }

    public static int Apply(SharedColorTheme theme)
    {
        // Check every target before modifying any of the shared materials.
        var targets = new HashSet<Material>();
        foreach (var binding in theme.MaterialBindings)
        {
            RequireTarget(binding.Material, ColorProperty);
            if (!targets.Add(binding.Material))
                throw new InvalidOperationException("A material has more than one color role: " + binding.Material.name);
            theme.ColorFor(binding.Role);
        }
        RequireTarget(theme.BackgroundMaterial, TextureProperty);
        RequireTarget(theme.MistMaterial, TintProperty);
        RequireTarget(theme.RimMaterial, TextureProperty);
        if (!targets.Add(theme.BackgroundMaterial) || !targets.Add(theme.MistMaterial) || !targets.Add(theme.RimMaterial))
            throw new InvalidOperationException("Background, mist and rim need their own material targets.");

        Texture background = theme.UseBackgroundColors ? SaveGradient(theme.BackgroundBottom, theme.BackgroundTop) : theme.BackgroundTexture;
        int changed = 0;
        foreach (var binding in theme.MaterialBindings)
            changed += SetColor(binding.Material, ColorProperty, theme.ColorFor(binding.Role));
        changed += SetColor(theme.MistMaterial, TintProperty, theme.MistTint);
        changed += SetTexture(theme.BackgroundMaterial, background);
        changed += SetTexture(theme.RimMaterial, theme.RimFadeTexture);

        AssetDatabase.SaveAssetIfDirty(theme);
        SceneView.RepaintAll();
        return changed;
    }

    private static Color BindCurrentColor(SharedColorTheme theme, SharedColorTheme.Role role, string relativePath)
    {
        var material = LoadMaterial(Materials + relativePath, ColorProperty);
        theme.BindMaterial(material, role);
        return material.GetColor(ColorProperty);
    }

    private static Material LoadMaterial(string path, string property)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) throw new InvalidOperationException("Missing AssetTest material: " + path);
        RequireTarget(material, property);
        return material;
    }

    private static void RequireTarget(Material material, string property)
    {
        if (!material || !material.HasProperty(property) ||
            !AssetDatabase.GetAssetPath(material).StartsWith(Root, StringComparison.Ordinal))
            throw new InvalidOperationException("Assign a material under " + Root + " with the " + property + " property.");
    }

    private static int SetColor(Material material, string property, Color color)
    {
        if (material.GetColor(property).Equals(color)) return 0;
        Undo.RecordObject(material, UndoLabel);
        material.SetColor(property, color);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return 1;
    }

    private static int SetTexture(Material material, Texture texture)
    {
        if (material.GetTexture(TextureProperty) == texture) return 0;
        Undo.RecordObject(material, UndoLabel);
        material.SetTexture(TextureProperty, texture);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return 1;
    }

    private static Texture2D SaveGradient(Color bottom, Color top)
    {
        const int height = 512;
        var existing = AssetDatabase.LoadMainAssetAtPath(GradientPath);
        var texture = existing as Texture2D;
        if (existing && (!texture || texture.width != 2 || texture.height != height || !texture.isReadable))
            throw new InvalidOperationException("The generated gradient path is already occupied: " + GradientPath);

        var pixels = new Color32[2 * height];
        for (int y = 0; y < height; y++)
        {
            float t = Mathf.SmoothStep(0f, 1f, y / (height - 1f));
            pixels[2 * y] = pixels[2 * y + 1] = Color.Lerp(bottom, top, t);
        }

        if (!texture)
        {
            texture = new Texture2D(2, height, TextureFormat.RGBA32, false)
            {
                name = "Shared Theme Background",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, GradientPath);
        }
        else
        {
            Undo.RegisterCompleteObjectUndo(texture, UndoLabel);
            texture.SetPixels32(pixels);
            texture.Apply();
            EditorUtility.SetDirty(texture);
            AssetDatabase.SaveAssetIfDirty(texture);
        }
        return texture;
    }
}
