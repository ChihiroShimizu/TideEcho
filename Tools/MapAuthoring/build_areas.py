import json, importlib
from PIL import Image
AREAS = [
 dict(id="harbor", displayName="星见岛码头", mod="harbor_walk",
      mapSprite="Assets/_TideEcho/Art/Maps/02_harbor_day_map.png",
      walkMask="Assets/_TideEcho/Art/Maps/Collision/harbor_walkable.png",
      pixelsPerUnit=40, cellPixels=8, origin=[0,0], cameraSize=5.0,
      exits=[dict(id="to_shop", rect=[512,0,606,20], targetArea="shop", targetSpawn="road_left")],
      npcs={"wataru_nanase":(380,700), "renji_kuga":(560,170)},
      interactions={
        "GET_SHELL":(585,1110), "DOCK_LOOK_AROUND":(735,1030), "HARBOR_WET_FOOTPRINTS":(577,820),
        "TIDE_GAUGE":(690,805), "BREAKWATER_LAMP":(290,705), "WAREHOUSE_DOOR":(640,300),
        "KUGA_PATROL_NOTICE":(585,110), "LIGHTHOUSE_BLOCKADE":(400,320), "REWIND_TEST":(460,230)}),
 dict(id="shop", displayName="七濑照相馆", mod="shop_walk",
      mapSprite="Assets/_TideEcho/Art/Maps/04_camera_shop_exterior_map.png",
      walkMask="Assets/_TideEcho/Art/Maps/Collision/shop_walkable.png",
      pixelsPerUnit=75, cellPixels=8, origin=[100,0], cameraSize=4.0,
      exits=[dict(id="to_harbor", rect=[0,760,18,1045], targetArea="harbor", targetSpawn="north")],
      npcs={"ruri_nanase":(600,530), "nagi_shiraishi":(230,330), "masago_mido":(960,700)},
      interactions={
        "S00_02_PHOTO_SHOP":(640,500), "S00_03_WATARU_PHOTO":(500,515), "CAMERA_TUTORIAL":(770,525),
        "S00_04_DARKROOM_NEGATIVE":(450,570), "S00_05_DARKROOM_NOTE":(820,580), "DEVELOPER_TRAY":(360,560),
        "PHOTO_DRYING_RACK":(890,420), "CLINIC_NOTICE":(230,200), "CLINIC_MEDICINE_CABINET":(230,460),
        "SHRINE_APPROACH_LOCKED":(1000,690), "SHRINE_WATER_BASIN":(900,760)}),
]
out = {"note": "像素坐标以地图左上角为原点。由 Tools/MapAuthoring 生成，可直接手改后重新运行 Tide Echo/Map/Build Areas From Painted Maps。", "areas": []}
problems = []
for a in AREAS:
    m = importlib.import_module(a["mod"])
    mask = Image.open(f'{a["id"] if a["id"]!="harbor" else "h"}_ov_mask.png'.replace("shop_ov","s_ov").replace("h_ov","h_ov")) if False else None
    mpath = {"harbor":"h_ov_mask.png","shop":"s_ov_mask.png"}[a["id"]]
    mask = Image.open(mpath)
    def ok(p): return mask.getpixel((min(max(int(p[0]),0),mask.width-1), min(max(int(p[1]),0),mask.height-1))) > 0
    spawns = [dict(id=k, px=list(v)) for k,v in m.SPAWNS.items()]
    for kind, d in (("spawn", m.SPAWNS), ("npc", a["npcs"]), ("interaction", a["interactions"])):
        for k,v in d.items():
            if not ok(v): problems.append((a["id"], kind, k, v))
    for e in a["exits"]:
        x0,y0,x1,y1 = e["rect"]
        if not ok(((x0+x1)/2,(y0+y1)/2)): problems.append((a["id"],"exit",e["id"],e["rect"]))
    out["areas"].append(dict(id=a["id"], displayName=a["displayName"], mapSprite=a["mapSprite"], walkMask=a["walkMask"],
        pixelsPerUnit=a["pixelsPerUnit"], cellPixels=a["cellPixels"], origin=a["origin"], cameraSize=a["cameraSize"],
        spawns=spawns, exits=a["exits"],
        npcs=[dict(characterId=k, px=list(v)) for k,v in a["npcs"].items()],
        interactions=[dict(dialogueNodeId=k, px=list(v)) for k,v in a["interactions"].items()]))
json.dump(out, open("areas.json","w"), ensure_ascii=False, indent=2)
print("problems:", problems)
