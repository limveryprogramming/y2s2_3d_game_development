using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class RecipeStep
{
    public PizzaAction action;          // 玩家这一步必须做什么
    [TextArea] public string hintText;  // 字幕(可选)
    public AudioClip hintVoice;         // 提示玩家怎么做的语音
}

// 右键 Project 窗口 > Create > KeyKey > Recipe 来新建食谱
[CreateAssetMenu(fileName = "Recipe_", menuName = "KeyKey/Recipe")]
public class RecipeSO : ScriptableObject
{
    public string recipeName;                          // 例如 Cheese Pizza
    public AudioClip orderVoice;                       // 例如 "我要一个芝士披萨!"
    public List<RecipeStep> steps = new List<RecipeStep>();
}
