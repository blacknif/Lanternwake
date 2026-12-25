# Lanternwake - river_graph
# Makes the river's shader out of the sea's (LanternwakeOcean.shadergraph), so both are the same water: same colours, ripples,
# shore foam and reflections. Changes only three things: the surface keeps the river's own height (and picks up the sea's waves
# at the mouth), falls and froth are laid on top, and it fades out where it runs into the sea. The code for that is in
# LanternwakeWaves.hlsl. Run again after changing the sea's graph:  python river_graph.py <sea graph> <river graph>
import json, sys, uuid
s = open(sys.argv[1], encoding="utf-8-sig").read(); d = json.JSONDecoder(); i = 0; O = []
while True:
    while i < len(s) and s[i].isspace(): i += 1
    if i >= len(s): break
    o, i = d.raw_decode(s, i); O.append(o)
by = {o["m_ObjectId"]: o for o in O}; g = O[0]; new = lambda: uuid.uuid4().hex
waves = next(o for o in O if o["m_Type"].endswith("CustomFunctionNode")); waves["m_FunctionName"] = "LanternwakeRiver"; waves["m_Name"] = "LanternwakeRiver (Custom Function)"
next(o for o in O if o["m_Type"].endswith("UniversalTarget"))["m_RenderFace"] = 0      # seen from below too, when you dive in the lake

def slot(k, name, out, size):
    v = {c: 0.0 for c in "xyzw"[:size]} if size > 1 else 0.0; o = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph.Vector%dMaterialSlot" % size, "m_ObjectId": new(), "m_Id": k, "m_DisplayName": name, "m_SlotType": int(out), "m_Hidden": False, "m_HideConnector": False, "m_ShaderOutputName": name, "m_StageCapability": 3, "m_CustomBinding": "", "m_Value": v, "m_DefaultValue": v}; o["m_Labels"] = []; O.append(o); return {"m_Id": o["m_ObjectId"]}
def node(kind, name, slots, x, y, **more):
    o = {"m_SGVersion": 0, "m_Type": "UnityEditor.ShaderGraph." + kind, "m_ObjectId": new(), "m_Group": {"m_Id": ""}, "m_Name": name, "m_DrawState": {"m_Expanded": True, "m_Position": {"serializedVersion": "2", "x": x, "y": y, "width": 200.0, "height": 100.0}}, "m_Slots": slots, "synonyms": [], "m_Precision": 0, "m_PreviewExpanded": False, "m_DismissedVersion": 0, "m_PreviewMode": 0, "m_CustomColors": {"m_SerializableColors": []}}; o.update(more); O.append(o); g["m_Nodes"].append({"m_Id": o["m_ObjectId"]}); return o["m_ObjectId"]
def wire(a, sa, b, sb): g["m_Edges"].append({"m_OutputSlot": {"m_Node": {"m_Id": a}, "m_SlotId": sa}, "m_InputSlot": {"m_Node": {"m_Id": b}, "m_SlotId": sb}})
def cut(b, sb):      # take the wire out of an input and say where it came from
    e = next(e for e in g["m_Edges"] if e["m_InputSlot"]["m_Node"]["m_Id"] == b and e["m_InputSlot"]["m_SlotId"] == sb); g["m_Edges"].remove(e); return e["m_OutputSlot"]["m_Node"]["m_Id"], e["m_OutputSlot"]["m_SlotId"]
fog = next(o for o in O if o.get("m_Name") == "Mix Fog")["m_ObjectId"]; alpha = next(o for o in O if o.get("m_Name") == "SurfaceDescription.Alpha")["m_ObjectId"]
colour_in = next(x["m_Id"] for x in (by[z["m_Id"]] for z in by[fog]["m_Slots"]) if x["m_DisplayName"] == "Colour")
foam = node("CustomFunctionNode", "LanternwakeRiverFoam (Custom Function)", [slot(0, "Colour", 0, 4), slot(1, "Alpha", 0, 1), slot(2, "River", 0, 4), slot(3, "Depth", 0, 4), slot(4, "Along", 0, 4), slot(5, "PositionWS", 0, 3), slot(6, "OutColour", 1, 4), slot(7, "OutAlpha", 1, 1)], 9000.0, 900.0, m_SGVersion=1, m_SourceType=0, m_FunctionName="LanternwakeRiverFoam", m_FunctionSource=waves["m_FunctionSource"], m_FunctionSourceUsePragmas=True, m_FunctionBody="")
wire(*cut(fog, colour_in), foam, 0); wire(*cut(alpha, 0), foam, 1); wire(foam, 6, fog, colour_in); wire(foam, 7, alpha, 0)
wire(node("VertexColorNode", "Vertex Color", [slot(0, "Out", 1, 4)], 8700.0, 900.0), 0, foam, 2)
for ch, k in ((1, 3), (2, 4)): wire(node("UVNode", "UV", [slot(0, "Out", 1, 4)], 8700.0, 900.0 + ch * 150, m_OutputChannel=ch), 0, foam, k)
wire(node("PositionNode", "Position", [slot(0, "Out", 1, 3)], 8700.0, 1400.0, m_SGVersion=1, m_Precision=1, m_PreviewMode=2, m_Space=4, m_PositionSource=0), 0, foam, 5)
g["m_ObjectId"] = g["m_ObjectId"]; open(sys.argv[2], "w", encoding="utf-8", newline="\n").write("\n\n".join(json.dumps(o, indent=4) for o in O) + "\n"); print("river graph:", len(O), "parts")
