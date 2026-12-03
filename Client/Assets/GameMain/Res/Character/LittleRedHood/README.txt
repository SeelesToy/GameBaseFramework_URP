像素小红帽 / 单手剑 Spine 动画资源
================================

造型：保留《月圆之夜》小红帽的红兜帽、银白发、红衣与单手剑，改为接近《元气骑士》小人的大头、短身体、短四肢和简洁像素五官。角色、武器与特效均重新绘制。
贴图由内置 image_gen 生成，再打包为原生低分辨率像素分件：统一 24 色调色板、二值透明、禁止平滑缩放。三个实际图集尺寸为 128x128、64x64、128x64；可编辑分件在 Tools/LittleRedHood/Images。
面向：屏幕右侧、三分之四视角。23 根骨骼，21 个插槽，28 个图集区域。角色约 44 原生像素高；1 个美术像素 = 8 Spine 单位。
版本：适配本项目 Spine 4.3 运行时（JSON 标记 4.3.74-beta）、Unity 2020.3.49f1c1 和 URP。

立即使用
--------
将 LittleRedHood.prefab 拖入场景，默认循环播放 idle。默认导入比例为 0.01，角色约 3.52 Unity 单位高；每个美术像素对应 0.08 Unity 单位。
Prefab 使用 LittleRedHood_UnitySkeletonData.asset、LittleRedHood_UnityAtlas.asset 与三个 *_URP.mat。第三页 LittleRedHoodFaces.png 包含六种表情、颈部与备用领口分件。同目录无 Unity 前缀的 Atlas / SkeletonData 是现有 Spine 导入器自动生成的资源；交付 Prefab 使用已经检查过的 URP 组合。
双击 Preview.html 可离线查看全部动作、慢放、拖动时间轴、显示骨骼和事件；该网页是审阅播放器，实际兼容性由本项目 Spine C# 运行时和 Unity 导入验证。
AnimationOverview.png 是真实 Spine 运行时采样姿态总览；CharacterPreview.png 是待机外观。
NeckExpressionReview.png 是六种像素表情的近景检查图。静态预览和网页均先以原生像素网格绘制整个人物，再按整数倍最近邻放大。

像素节奏与表情
--------------
大头直接衔接短领口，连接分件埋入衣领下方。全身骨架与动作已按短臂、短腿重新设计，倒地时按大头宽度调整落地高度。
表情使用统一画布与附件尺寸，避免单独裁紧后头部尺寸跳变。包含平静、眨眼、攻击用力、受击痛苦、饮药、疲惫六种状态；通过 head 插槽附件关键帧同步到动作。
姿态采用 12 fps stepped 关键帧，位移按 8 Spine 单位的像素网格取整；命中、道具等事件保留原来的精确时刻。待机含眨眼，饮药根据像素嘴部位置求解短臂，药瓶为开口瓶。
Unity 材质使用 Point 纹理过滤，无 mipmap、无压缩。场景相机仍由项目控制；若要让最终画面的像素与预览一样严格对齐，应让相机按原生像素网格渲染并整数倍放大。动画切换混合时长仍遵循 SkeletonDataAsset 的项目配置。

动作名称
--------
idle             待机呼吸、披风和剑尖摆动（循环）
walk             原地循环行走，双腿交替迈步、身体起伏、披风轻摆
attack_01        斜斩
attack_02        反手挑斩
attack_03        蓄力重斩
attack_combo     已衔接的三段连招
defend           举剑格挡、受力、收势
defend_loop      持续防御（循环）
dodge            后撤低伏闪避
skill_cast       聚力举剑、剑光释放（附光环和冲击特效）
knockdown        倒地
down_loop        倒地保持（循环）
getup            撑地起身
knockback        腾空、翻转、落地
pickup           蹲身拾取、收纳药剂
use_item         举起药剂、饮用、收手

各动作持续时间、循环标记及事件精确时刻见 AnimationManifest.json。
walk 为原地循环，角色实际平移由游戏移动逻辑控制；切换移动状态时播放 walk，停止移动时切回 idle。
knockdown 和 knockback 的末帧与 down_loop、getup 的首帧一致；循环动作首尾一致。
attack_combo 用于直接播放完整连段；交互连招可按 combo_open / combo_close 窗口切换 attack_01/02/03。

代码接入（现有 Spine.Unity.SkeletonAnimation）
--------------------------------------------
var state = skeletonAnimation.AnimationState;
state.SetAnimation(0, "attack_combo", false);
state.AddAnimation(0, "idle", true, 0f);

倒地流程：knockdown 或 knockback -> down_loop；允许起身时播放 getup -> idle。
受击、闪避、技能打断前一动作时，在同一轨道使用 SetAnimation。

事件与逻辑边界
--------------
hit                 Int=1/2/3：三段普攻；Int=10：技能命中
combo_open/close    连招输入窗口，Int 为下一段编号
guard_on/off        单次格挡窗口
invulnerable_on/off 闪避无敌窗口
skill_charge        开始蓄力
skill_release       技能释放点
land                踏步或身体落地
getup_complete      起身完成
footstep            walk 脚步落点（左右脚编号见事件参数）
item_pickup         拾取生效点
item_use            使用道具生效点

订阅 AnimationState.Event 获取这些标记。这里只提供骨骼动画和视觉附件；伤害、碰撞、无敌状态、物品入包、药剂效果与角色实体移动需接入项目游戏逻辑。动作被打断时，业务逻辑应主动清理格挡/无敌状态，不能仅等待被打断动作的 off 事件。
motion 是视觉偏移骨骼；所有动作实体根节点保持原位。闪避包含短距离视觉后撤并归零；击飞包含视觉纵向弧线，水平击退由游戏决定。
药剂为示例可替换附件；武器位于 weapon 骨骼，手部和剑柄独立，便于换武器。

编辑与重建
----------
本交付提供 Spine JSON + Atlas + PNG + 分件源图，不包含原生 .spine 二进制工程。
在兼容的 Spine 4.3 编辑器选择 Import Data 导入 LittleRedHood.json，再将图片目录指向仓库 Tools/LittleRedHood/Images，保存为自己的 .spine 工程即可继续编辑。
官方导入说明：https://esotericsoftware.com/spine-import#Data

Tools/LittleRedHood/PIXEL_ART_PROMPTS.txt  本版像素角色、表情与特效的完整生成提示词
Tools/LittleRedHood/PixelSource/      本版生成原图，供重复打包
Tools/LittleRedHood/prepare_pixel_assets.ps1 原生像素缩放、统一调色板、透明与图集打包
Tools/LittleRedHood/Images/           可编辑的原生像素分件
Tools/LittleRedHood/Archive/IllustratedV2/ 上一版手绘风格的本地备份（不纳入版本控制）
Tools/LittleRedHood/animations.js     带中文动作注释的关键姿态定义
Tools/LittleRedHood/build_assets.js   重建骨架 JSON、Atlas 与动作清单
Tools/LittleRedHood/build_preview.js  重建离线预览页
Tools/LittleRedHood/validate.ps1      使用项目原始 Spine 源码进行 60fps 验证（PowerShell 7）
Tools/LittleRedHood/render_preview.ps1 从验证器导出的真实顶点绘制预览

在仓库根目录执行：
pwsh -NoProfile -File Tools/LittleRedHood/prepare_pixel_assets.ps1
node Tools/LittleRedHood/build_assets.js
pwsh -NoProfile -File Tools/LittleRedHood/validate.ps1
pwsh -NoProfile -File Tools/LittleRedHood/render_preview.ps1
node Tools/LittleRedHood/build_preview.js

Unity 菜单 Tools/Little Red Hood/Create or validate Spine assets 可再次检查 Prefab 与导入资源。
Unity 菜单 Tools/Little Red Hood/Render action previews 可导出每动作五个实际 Unity 渲染帧。
自动构建会同步本资源的图集页列表并刷新缓存，以便新增表情页生效；保留已有 Prefab、材质编辑、导入比例和混合配置。按源文件哈希跳过重复构建。

验证报告输出到 Tools/LittleRedHood/Validation/（生成缓存，不纳入版本控制）。
所有项目资源均附 Unity .meta。贴图使用 Point + Clamp，关闭 mipmap 与压缩，禁止非二次幂缩放，采用直通 Alpha 的 Spine URP 材质。
