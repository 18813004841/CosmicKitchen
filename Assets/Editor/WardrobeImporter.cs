using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

// Binary pairs from ArtSource/StickmanV5/Equipment/export_gallery.py.
// The body carries the eye mask, equipment carries sRGB + finish in alpha.
[ScriptedImporter(4, "wardrobe")]
public class WardrobeImporter : ScriptedImporter
{
    public static readonly string[] Roles = { "Warrior", "Mage", "Healer", "Archer", "Warlock" };

    public override void OnImportAsset(AssetImportContext ctx)
    {
        using var reader = new BinaryReader(File.OpenRead(ctx.assetPath));
        if (new string(reader.ReadChars(4))!="WDR2") throw new InvalidDataException("Re-export Heroes.wardrobe");
        Vector3 ReadVector() => new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        foreach (string role in Roles)
        foreach (string part in new[] { "Body", "Gear" })
        {
            int count = reader.ReadInt32(), length = reader.ReadInt32();
            if (count <= 0 || length <= 0 || length % 3 != 0 ||
                29L*count + 4L*length > reader.BaseStream.Length-reader.BaseStream.Position)
                throw new InvalidDataException(role + part);
            var bind = new Matrix4x4[9];
            var weights = new BoneWeight[count];
            if (part=="Gear")
            {
                for(int i=0;i<6;i++) bind[i]=Matrix4x4.Translate(-ReadVector());
                bind[6]=bind[7]=bind[8]=bind[1];
            }
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var colors = new Color32[count];
            for (int i=0; i<count; i++)
            {
                positions[i]=ReadVector();
                normals[i]=ReadVector();
                colors[i]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
                int slot=reader.ReadByte();
                weights[i]=new BoneWeight { boneIndex0=slot, weight0=1 };
                if(slot==8)
                {
                    // Keep the shoulder seam and the sides attached to the original front panels.
                    Vector3 back=bind[1].MultiplyPoint3x4(positions[i]);
                    float trail=Mathf.InverseLerp(.09f,-.32f,back.y)
                              * Mathf.InverseLerp(-.015f,-.26f,back.z);
                    weights[i]=trail>.5f ?
                        new BoneWeight { boneIndex0=8,weight0=trail,boneIndex1=2,weight1=1-trail } :
                        new BoneWeight { boneIndex0=2,weight0=1-trail,boneIndex1=8,weight1=trail };
                }
                // Feather the front hem into two virtual bones driven by raised knees.
                if ((role=="Warrior" && slot==1) ||
                    ((role=="Archer" || role=="Healer") && slot==2))
                {
                    var p=bind[1].MultiplyPoint3x4(positions[i]);
                    float lift=Mathf.InverseLerp(.035f,-.095f,p.y)*Mathf.InverseLerp(.01f,.09f,p.z);
                    if(role=="Healer") lift*=Mathf.InverseLerp(.35f,.13f,Mathf.Abs(p.x));
                    if(lift>0)
                    {
                        float side=Mathf.InverseLerp(-.08f,.08f,p.x);
                        weights[i]=new BoneWeight { boneIndex0=slot,weight0=1-lift,
                            boneIndex1=6,weight1=lift*side,boneIndex2=7,weight2=lift*(1-side) };
                    }
                }
            }
            var indices = new int[length];
            for (int i=0; i<length; i++) indices[i]=reader.ReadInt32();
            var mesh = new Mesh {
                name=role+part, indexFormat=count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices=positions, normals=normals, colors32=colors, triangles=indices
            };
            if (part=="Gear")
            {
                mesh.bindposes=bind;
                mesh.boneWeights=weights;
            }
            ctx.AddObjectToAsset(mesh.name,mesh);
            if (role==Roles[0] && part=="Body") ctx.SetMainObject(mesh);
        }
    }
}
