// 放在 Scripts 文件夹即可(不用挂在物体上)

// 玩家可以做的披萨步骤
public enum PizzaAction
{
    Dough,      // 面团
    Sauce,      // 番茄酱
    Cheese,     // 芝士
    Ham,        // 火腿
    Pineapple,  // 菠萝
    Banana,     // 香蕉
    Bake,       // 烘烤
    Cut         // 切块
}

// Animatronic 的动画。
// 注意:Animator 里的 State 名字必须和这里的名字一模一样!
public enum AnimatronicAnim
{
    Idle,
    GiveOrder,
    Correct,
    Wrong,
    Angry,
    JumpScare
}
