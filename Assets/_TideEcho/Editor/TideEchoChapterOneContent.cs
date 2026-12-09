using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CharacterAnim2D;
using DialogueStage;

namespace TideEcho.EditorTools
{
    /// <summary>
    /// 第一章内容的场景配置（可重复运行）：
    ///   NPC / 调查点的定义（位置由 areas.json + Build Areas 决定）、CG 库、回溯海岸美术、剧情道具导演，最后重建区域。
    /// </summary>
    public static class TideEchoChapterOneContent
    {
        private const string Root = "Assets/_TideEcho";
        private const string NpcDb = Root + "/Resources/NPC/ChapterOneNpcs.asset";
        private const string PointDb = Root + "/Resources/Interaction/ChapterOneInteractables.asset";
        private const string NpcPrefabs = Root + "/Resources/Prefabs/NPC/";

        private static DialogueCondition C(string key, string op, int value = 0) => new DialogueCondition { key = key, op = op, value = value };
        private static DialogueCondition Loop1 => C("loopIndex", ">=", 1);
        private static DialogueCondition BeforeNight => C("minute", "<", 1320);

        [MenuItem("Tide Echo/Setup/Chapter One Content (NPCs, Points, CG, Shore Art)")]
        public static void Apply()
        {
            var notes = new List<string>();
            EnsureSawakoPrefab(notes);
            ConfigureNpcs(notes);
            ConfigurePoints(notes);
            ConfigureCgLibrary(notes);
            ConfigureShoreArt(notes);
            EnsureSceneObject<StoryPropDirector>("StoryPropDirector", notes);
            // 竖长的室内图比 16:9 的画面窄，露出的地方用深色而不是天蓝色
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.03f, 0.05f, 1f); EditorUtility.SetDirty(cam); }
            AssetDatabase.SaveAssets();
            TideEchoAreaBuilder.BuildAreas(false);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[Tide Echo] Chapter one content applied: " + string.Join("；", notes));
        }

        // ---------------- NPC ----------------

        private static void EnsureSawakoPrefab(List<string> notes)
        {
            string path = NpcPrefabs + "sawako_shiraishi.prefab";
            if (File.Exists(path)) return;
            var root = PrefabUtility.LoadPrefabContents(NpcPrefabs + "nagi_shiraishi.prefab");
            root.name = "sawako_shiraishi";
            foreach (var animator in root.GetComponentsInChildren<CompositeCharacterAnimator>(true))
            {
                TideEchoDemoSceneBuilder.BuildCharacterFrameSets(animator, "sawako_shiraishi");
                animator.defaultAction = "sit";
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.ImportAsset(path);
            notes.Add("佐和子预制体");
        }

        private static GameObject Prefab(string id) => AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefabs + id + ".prefab");

        private static DialogueCondition After(int h, int m) => C("minute", ">=", h * 60 + m);
        private static DialogueCondition Before(int h, int m) => C("minute", "<", h * 60 + m);
        private static DialogueCondition Loop0 => C("loopIndex", "==", 0);
        private static DialogueCondition Never => C("loopIndex", "<", 0);

        private static void ConfigureNpcs(List<string> notes)
        {
            var db = AssetDatabase.LoadAssetAtPath<NpcSpawnDatabase>(NpcDb);
            var list = db.npcs != null ? db.npcs.ToList() : new List<NpcSpawnDefinition>();

            // 序章用的那几个（没有 spawnId 的）只在第 0 周目出现
            foreach (var n in list.Where(n => string.IsNullOrEmpty(n.spawnId))) AddCondition(n, Loop0);
            foreach (var key in new[] { "ruri_night", "masago_inn", "nagi_inn", "ruri_west", "wataru_west", "masago_fest" })
            {
                var n = list.FirstOrDefault(x => x.Key == key);
                if (n != null) AddCondition(n, Loop0);
            }

            // ---- 第一章 v4 ----
            // 序章：栈桥上的璃（16:20–17:00，说完话就走）
            Upsert(list, "ruri_dock_s00", "七濑璃", "ruri_nanase", "S00_RURI_DOCK", Loop0, Before(17, 0), C("s00_ruri_dock", "!flag"));
            // 第一章：栈桥上的璃
            Upsert(list, "ruri_dock", "七濑璃", "ruri_nanase", "NPC_RURI_DOCK", Loop1, Before(17, 0), C("ch1_ruri_left", "!flag"));
            Upsert(list, "kuga_dock", "久我莲司", "renji_kuga", "NPC_KUGA_DOCK", Loop1, After(16, 40), Before(17, 10));
            Upsert(list, "masago_dock", "御堂真砂", "masago_mido", "MASAGO_DOCK_IDLE", Loop1, After(17, 40), Before(18, 0));
            Upsert(list, "masago_dinner", "御堂真砂", "masago_mido", "NPC_MASAGO_DINNER", Loop1, After(19, 10), Before(21, 0));
            Upsert(list, "nagi_dinner", "白石凪", "nagi_shiraishi", "NPC_NAGI_DINNER", Loop1, After(19, 10), Before(20, 0));
            Upsert(list, "ruri_darkroom", "七濑璃", "ruri_nanase", "NPC_RURI_DARK", Loop1, C("s01_into_darkroom", "flag"), C("night_go", "!flag"));
            Upsert(list, "nagi_clinic", "白石凪", "nagi_shiraishi", "NPC_NAGI_CLINIC", Loop1, After(20, 0), Before(23, 0));
            Upsert(list, "sawako_ward", "白石佐和子", "sawako_shiraishi", "NPC_SAWAKO", Loop1);
            Upsert(list, "renji_west", "久我莲司", "renji_kuga", "NPC_RENJI_WEST", Loop1, C("west_pass", "!flag"), C("night_go", "flag"));
            Upsert(list, "ruri_west_ch1", "七濑璃", "ruri_nanase", "NPC_RURI_WEST_CH1", Loop1, C("west_pass", "!flag"), C("night_go", "flag"));
            Upsert(list, "ruri_cave_mouth", "七濑璃", "ruri_nanase", "NPC_RURI_CAVE_MOUTH", Loop1, C("west_pass", "flag"), C("ruri_inside", "!flag"));
            Upsert(list, "ruri_cave", "七濑璃", "ruri_nanase", "NPC_RURI_CAVE", Loop1, C("ruri_inside", "flag"));

            db.npcs = list.ToArray();
            EditorUtility.SetDirty(db);
            notes.Add("NPC " + db.npcs.Length);
        }

        private static void Upsert(List<NpcSpawnDefinition> list, string key, string name, string characterId, string node, params DialogueCondition[] when)
        {
            var def = list.FirstOrDefault(n => n.Key == key);
            if (def == null) { def = new NpcSpawnDefinition { spawnId = key }; list.Add(def); }
            def.displayName = name;
            def.characterId = characterId;
            def.prefab = Prefab(characterId);
            def.dialogueNodeId = node;
            def.showWhen = when;
        }

        private static void AddCondition(NpcSpawnDefinition def, DialogueCondition c)
        {
            var conds = def.showWhen != null ? def.showWhen.ToList() : new List<DialogueCondition>();
            if (conds.Any(x => x.key == c.key && x.op == c.op)) return;
            conds.Add(c);
            def.showWhen = conds.ToArray();
        }

        // ---------------- 调查点 ----------------

        private static void ConfigurePoints(List<string> notes)
        {
            var db = AssetDatabase.LoadAssetAtPath<InteractionSpawnDatabase>(PointDb);
            var list = db.points != null ? db.points.ToList() : new List<InteractionSpawnDefinition>();

            // 序章才有的东西：第一章里不出现
            foreach (var id in new[] { "DOCK_LOOK_AROUND", "HARBOR_WET_FOOTPRINTS", "BREAKWATER_LAMP", "TIDE_GAUGE", "WAREHOUSE_DOOR",
                                       "LIGHTHOUSE_BLOCKADE", "CLINIC_NOTICE", "CLINIC_MEDICINE_CABINET", "SHRINE_APPROACH_LOCKED", "SHRINE_WATER_BASIN", "NPC_RURI" })
            {
                var def = list.FirstOrDefault(p => p.dialogueNodeId == id);
                if (def != null) AddPointCondition(def, Loop0);
            }
            // 旧第一章的点：不用了
            foreach (var id in new[] { "REWIND_TEST", "CROWBAR_CRATE", "CAMERA_ECHO_TRACE", "FLASH_BLUE_FILM", "S00_03_WATARU_PHOTO", "CAMERA_TUTORIAL",
                                       "S00_04_DARKROOM_NEGATIVE", "S00_05_DARKROOM_NOTE", "DEVELOPER_TRAY", "PHOTO_DRYING_RACK", "WARD_RECORDER_OLD" })
            {
                var def = list.FirstOrDefault(p => p.dialogueNodeId == id);
                if (def != null) def.showWhen = new[] { Never };
            }

            // 码头
            Point(list, "GET_FLASHLIGHT", "渔协储物柜", "", Loop1, C("flashlight", "!item"));
            Point(list, "GET_CROWBAR", "栈桥边的木箱", "", Loop1, C("crowbar", "!item"));
            Point(list, "KUGA_PATROL_NOTICE", "告示板", "");
            Point(list, "S00_01_CREW", "老岩", "", Before(18, 0));
            Point(list, "CH1_CAT", "三花猫", "", Loop1);
            Point(list, "AZHE_DOCK", "阿哲", "", Loop1, After(17, 0), Before(19, 0));
            // 潮灯屋
            Point(list, "INN_PHOTO_FRAME", "大厅相框", "", Loop1);
            // 暗房
            Point(list, "DARK_RACK", "看片台·晾架", "", Loop1);
            Point(list, "DARK_TINS", "架子上的铁盒", "", Loop1);
            Point(list, "DARK_TANK", "显影罐", "", Loop1);
            Point(list, "DARK_DRAWER", "抽屉", "", Loop1);
            // 诊所
            Point(list, "CH1_CLINIC_SIGN", "门牌", "", Loop1, Before(20, 0));
            Point(list, "WARD_RECORDER", "床头的录音笔", "", Loop1);
            // 西岸
            Point(list, "WEST_SIGN", "潮位木牌", "", Loop1);
            Point(list, "KUGA_BOOTH", "岗亭的窗口", "", Loop1);
            Point(list, "WEST_WAREHOUSE", "西岸旧仓库", "", Loop1, C("west_pass", "!flag"));
            Point(list, "WEST_SHADOW", "岗亭边的阴影", "", Loop1, C("west_pass", "!flag"));
            Point(list, "WEST_REEF_PATH", "退潮的礁石滩", "", Loop1, C("west_pass", "!flag"));
            Point(list, "CAVE_ENTRANCE", "礁洞入口", "", Loop1, C("west_pass", "flag"), C("ruri_inside", "!flag"));
            Lit(Point(list, "REEF_MARK", "礁石上的白漆记号", "", C("west_pass", "!flag"), C("reef_mark_seen", "!flag")));
            // 礁洞：黑的，只有手电照到才看得见
            Lit(Point(list, "VALVE_LEFT", "阀门（左）", "", Loop1, C("valves_done", "!flag")));
            Lit(Point(list, "VALVE_MID", "阀门（中）", "", Loop1, C("valves_done", "!flag")));
            Lit(Point(list, "VALVE_RIGHT", "阀门（右）", "", Loop1, C("valves_done", "!flag")));
            Lit(Point(list, "CAVE_MARKS", "洞壁的刻度", "", Loop1, C("valves_done", "!flag")));
            Lit(Point(list, "CAVE_CRACK", "右边的裂缝", "", Loop1, C("valves_done", "!flag")));
            Point(list, "CAVE_SPEAKER", "门边的扬声器", "", Loop1, C("valves_done", "!flag"));

            db.points = list.ToArray();
            EditorUtility.SetDirty(db);
            notes.Add("调查点 " + db.points.Length);
        }

        private static void AddPointCondition(InteractionSpawnDefinition def, DialogueCondition c)
        {
            var conds = def.showWhen != null ? def.showWhen.ToList() : new List<DialogueCondition>();
            if (conds.Any(x => x.key == c.key && x.op == c.op && x.value == c.value)) return;
            conds.Add(c);
            def.showWhen = conds.ToArray();
        }

        private static void Lit(InteractionSpawnDefinition def)
        {
            def.hiddenUntilLit = true;
            def.requiredTool = ToolType.None;
        }

        private static InteractionSpawnDefinition Point(List<InteractionSpawnDefinition> list, string node, string name, string evidence, params DialogueCondition[] when)
        {
            var def = list.FirstOrDefault(p => p.dialogueNodeId == node);
            if (def == null) { def = new InteractionSpawnDefinition { dialogueNodeId = node }; list.Add(def); }
            def.displayName = name;
            def.evidenceId = evidence;
            def.notebookEntry = "";
            def.hideHintAfterInteract = false;
            def.showIcon = true;
            def.iconScale = 0.22f;
            def.colliderRadius = 0.6f;
            def.showWhen = when;
            def.requiredTool = ToolType.None;
            def.hiddenUntilLit = false;
            return def;
        }

        // ---------------- CG / 海岸 ----------------

        private static void ConfigureCgLibrary(List<string> notes)
        {
            var cg = Object.FindObjectOfType<CgView>(true);
            if (cg == null) { notes.Add("没有 CgView（先运行 Setup Prologue Systems）"); return; }
            var sprites = new List<Sprite>();
            foreach (var dir in new[] { Root + "/Art/CG" })
                foreach (var f in Directory.GetFiles(dir, "*.png").OrderBy(p => p))
                {
                    var s = LoadSprite(f, 100f);
                    if (s != null) sprites.Add(s);
                }
            cg.library = sprites.ToArray();
            EditorUtility.SetDirty(cg);
            notes.Add("CG " + sprites.Count);
        }

        private static void ConfigureShoreArt(List<string> notes)
        {
            var shore = Object.FindObjectOfType<TideShoreView>(true);
            if (shore == null) return;
            string dir = Root + "/Art/UI/rewind_shore/";
            var content = shore.root != null ? shore.root.transform : shore.transform;
            SetImage(content, "Sand", LoadSprite(dir + "rewind_sand.png", 100f));
            SetImage(content, "Sea", LoadSprite(dir + "rewind_water.png", 100f));
            if (shore.sea != null) SetImage(shore.sea, "WetSand", LoadSprite(dir + "rewind_wet_sand.png", 100f));
            shore.foamFrames = Enumerable.Range(1, 8).Select(i => LoadSprite(dir + "rewind_foam_0" + i + ".png", 100f)).Where(s => s != null).ToArray();
            if (shore.foam != null && shore.foamFrames.Length > 0) shore.foam.sprite = shore.foamFrames[0];
            shore.idleFrames = Enumerable.Range(1, 4).Select(i => LoadSprite(dir + "rewind_sumito_0" + i + ".png", 100f)).Where(s => s != null).ToArray();
            shore.soakedSprite = LoadSprite(dir + "rewind_sumito_ankle_flooded.png", 100f);
            if (shore.sumito != null && shore.idleFrames.Length > 0)
            {
                shore.sumito.sprite = shore.idleFrames[0];
                shore.sumito.rectTransform.sizeDelta = new Vector2(360f, 360f);
                shore.sumito.preserveAspect = true;
            }
            if (shore.captionText != null) shore.captionText.rectTransform.anchoredPosition = new Vector2(0f, 190f);
            EditorUtility.SetDirty(shore);
            notes.Add("回溯海岸美术");
        }

        private static void SetImage(Transform parent, string child, Sprite sprite)
        {
            var t = parent.Find(child);
            if (t == null || sprite == null) return;
            var img = t.GetComponent<Image>();
            if (img == null) return;
            img.sprite = sprite;
            EditorUtility.SetDirty(img);
        }

        private static Sprite LoadSprite(string path, float ppu)
        {
            path = path.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void EnsureSceneObject<T>(string name, List<string> notes) where T : Component
        {
            if (Object.FindObjectOfType<T>(true) != null) return;
            var go = new GameObject(name);
            go.AddComponent<T>();
            notes.Add(name);
        }
    }
}
