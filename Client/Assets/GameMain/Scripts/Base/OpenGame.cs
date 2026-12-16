#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using System;

public class OpenGame
{
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    [MenuItem("Game/Back To Init", false, 20)]
    public static void BackToInit()
    {
        OpenScene("Assets/Scenes/Init.unity");
    }
    
    [MenuItem("Game/Back To MainStage", false, 20)]
    public static void BackToMainStage()
    {
        OpenScene("Assets/GameMain/Res/Scenes/BattleStage.unity");
    }
    
    private static void OpenScene(string path)
    {
        try
        {
            EditorSceneManager.OpenScene(path);
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("提示", "运行模式下不能操作！" + e.Message, "确定");
        }
    }
}
#endif
