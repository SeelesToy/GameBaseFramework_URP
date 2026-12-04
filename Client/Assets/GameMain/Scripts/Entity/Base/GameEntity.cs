using UnityGameFramework.Runtime;

public enum EntityType
{
    None,  //未赋值
    Player,  //玩家
    Friendly,  //友好单位
    Enemy,  //敌人
    Neutral,  //中立
    NonDestructible,  //不可销毁
}
public class GameEntity : EntityLogic
{
    protected EntityType m_EntityType = EntityType.None;
    protected int m_Health = 0;
    protected int m_MaxHealth = 0;

    protected virtual void OnInit(EntityType type)
    {
        m_EntityType = type;
    }
}
