using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace TerrainBlocks
{
    [Preserve]
    public class BlockShapeTerrainCube : BlockShapeCube
    {
        [PublicizedFrom(EAccessModifier.Private)]
        private new readonly Vector3[] v = new Vector3[8];

        private static readonly Vector2 cUvEmpty = Vector2.zero;
        private static readonly Vector2 cUv1_0 = new Vector2(1f, 0f);
        private static readonly Vector2 cUv0_1 = new Vector2(0f, 1f);

        private static readonly Color cColUnderTerrain = new Color(0f, 0f, 0f, 1f);
        private static readonly Color cColDirt = new Color(1f, 0f, 0f, 1f);
        private static readonly Color cColGravel = new Color(0f, 1f, 0f, 1f);
        private static readonly Color cColCoal = new Color(0f, 0f, 1f, 1f);
        private static readonly Color cColAsphalt = new Color(0f, 0f, 0f, 0.8f);

        public BlockShapeTerrainCube()
        {
            IsSolidCube = true;
            IsSolidSpace = true;
            IsRotatable = true;
            IsOmitTerrainSnappingUp = true;
        }

        public override bool IsTerrain()
        {
            // MUST return false so Marching Cubes never touches this block or smooths it into the terrain!
            return false;
        }

        public override bool isRenderFace(BlockValue _blockValue, BlockFace _face, BlockValue _adjBlockValue)
        {
            return !_adjBlockValue.Block.shape.IsSolidCube;
        }

        public override int getFacesDrawnFullBitfield(BlockValue _blockValue)
        {
            return 63;
        }

        public override Quaternion GetPreviewRotation()
        {
            return Quaternion.AngleAxis(55f, Vector3.up) * Quaternion.AngleAxis(10f, Vector3.forward);
        }

        public static void GetTerrainVertexData(int texId, out Color color, out Vector2 uv, out Vector2 uv2, out Vector2 uv3, out Vector2 uv4)
        {
            uv = cUvEmpty;
            uv2 = cUvEmpty;
            uv3 = cUvEmpty;
            uv4 = cUvEmpty;

            switch (texId)
            {
                case 6: // Snow Ground (biome splat, same as vanilla MC)
                case 185: // Desert Sand (biome splat, same as vanilla MC)
                    color = Color.clear;
                    break;
                case 195: // Pine Forest Ground
                case 288: // Burnt Forest Ground
                    color = cColDirt;
                    color.a = 0.1f;
                    break;
                case 2: // Plain Dirt
                    color = cColDirt;
                    break;
                case 11: // Gravel
                    color = cColGravel;
                    break;
                case 34: // Coal Ore
                    color = cColCoal;
                    break;
                case 10: // Asphalt
                    color = cColAsphalt;
                    uv = cUv1_0;
                    break;
                case 33: // Iron Ore
                    color = cColUnderTerrain;
                    uv = cUv0_1;
                    break;
                case 300: // Potassium Nitrate
                    color = cColUnderTerrain;
                    uv2 = cUv1_0;
                    break;
                case 1: // Natural Stone
                case 569:
                case 570:
                    color = cColUnderTerrain;
                    uv2 = cUv0_1;
                    break;
                case 184: // Sandstone
                    color = cColUnderTerrain;
                    uv3 = cUv1_0;
                    break;
                case 440: // Oil Shale
                    color = cColUnderTerrain;
                    uv3 = cUv0_1;
                    break;
                case 316: // Lead Ore
                    color = cColUnderTerrain;
                    uv4 = cUv1_0;
                    break;
                case 438: // Wasteland Rubble
                    color = cColUnderTerrain;
                    color.a = 0.4f;
                    uv4 = cUv0_1;
                    break;
                case 439: // Wood Debris
                    color = cColUnderTerrain;
                    uv4 = cUv0_1;
                    break;
                default:
                    color = cColUnderTerrain;
                    uv2 = cUv0_1;
                    break;
            }
        }

        [PublicizedFrom(EAccessModifier.Private)]
        private void RenderTerrainQuad(VoxelMeshTerrain vmt, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Color color, Vector2 uv, Vector2 uv2, Vector2 uv3, Vector2 uv4, int submesh)
        {
            if (vmt.m_Vertices.Count > 786428) return;

            int curTri = vmt.CurTriangleIndex;

            int num = vmt.m_Vertices.Alloc(4);
            vmt.m_Vertices[num] = v0;
            vmt.m_Vertices[num + 1] = v1;
            vmt.m_Vertices[num + 2] = v2;
            vmt.m_Vertices[num + 3] = v3;

            int collCount = vmt.m_CollVertices.Count;
            vmt.m_CollVertices.Add(v0);
            vmt.m_CollVertices.Add(v1);
            vmt.m_CollVertices.Add(v2);
            vmt.m_CollVertices.Add(v3);

            num = vmt.m_Normals.Alloc(4);
            vmt.m_Normals[num] = Vector3.Cross(v3 - v0, v1 - v0).normalized;
            vmt.m_Normals[num + 1] = Vector3.Cross(v0 - v1, v2 - v1).normalized;
            vmt.m_Normals[num + 2] = Vector3.Cross(v1 - v2, v3 - v2).normalized;
            vmt.m_Normals[num + 3] = Vector3.Cross(v2 - v3, v0 - v3).normalized;

            num = vmt.m_ColorVertices.Alloc(4);
            vmt.m_ColorVertices[num] = color;
            vmt.m_ColorVertices[num + 1] = color;
            vmt.m_ColorVertices[num + 2] = color;
            vmt.m_ColorVertices[num + 3] = color;

            num = vmt.m_Indices.Alloc(6);
            vmt.m_Indices[num] = curTri;
            vmt.m_Indices[num + 1] = curTri + 2;
            vmt.m_Indices[num + 2] = curTri + 1;
            vmt.m_Indices[num + 3] = curTri + 3;
            vmt.m_Indices[num + 4] = curTri + 2;
            vmt.m_Indices[num + 5] = curTri;

            vmt.m_CollIndices.Add(collCount);
            vmt.m_CollIndices.Add(collCount + 2);
            vmt.m_CollIndices.Add(collCount + 1);
            vmt.m_CollIndices.Add(collCount + 3);
            vmt.m_CollIndices.Add(collCount + 2);
            vmt.m_CollIndices.Add(collCount);

            num = vmt.m_Uvs.Alloc(4);
            vmt.m_Uvs.Items[num] = uv;
            vmt.m_Uvs.Items[num + 1] = uv;
            vmt.m_Uvs.Items[num + 2] = uv;
            vmt.m_Uvs.Items[num + 3] = uv;

            num = vmt.UvsCrack.Alloc(4);
            vmt.UvsCrack.Items[num] = uv2;
            vmt.UvsCrack.Items[num + 1] = uv2;
            vmt.UvsCrack.Items[num + 2] = uv2;
            vmt.UvsCrack.Items[num + 3] = uv2;

            num = vmt.m_Uvs3.Alloc(4);
            vmt.m_Uvs3.Items[num] = uv3;
            vmt.m_Uvs3.Items[num + 1] = uv3;
            vmt.m_Uvs3.Items[num + 2] = uv3;
            vmt.m_Uvs3.Items[num + 3] = uv3;

            num = vmt.m_Uvs4.Alloc(4);
            vmt.m_Uvs4.Items[num] = uv4;
            vmt.m_Uvs4.Items[num + 1] = uv4;
            vmt.m_Uvs4.Items[num + 2] = uv4;
            vmt.m_Uvs4.Items[num + 3] = uv4;

            vmt.CurTriangleIndex += 4;

            vmt.AddIndices(curTri, curTri + 2, curTri + 1, submesh);
            vmt.AddIndices(curTri + 3, curTri + 2, curTri, submesh);
        }

        public override void renderFace(Vector3i _worldPos, BlockValue _blockValue, Vector3 _drawPos, BlockFace _face, Vector3[] _vertices, LightingAround _lightingAround, TextureFullArray _textureFullArray, VoxelMesh[] _meshes, MeshPurpose _purpose = MeshPurpose.World)
        {
            byte meshIndex = _blockValue.Block.MeshIndex;
            VoxelMesh voxelMesh = _meshes[meshIndex];
            if (voxelMesh == null)
            {
                return;
            }

            byte sun = _lightingAround[LightingAround.Pos.Middle].sun;
            byte blocklight = _lightingAround[LightingAround.Pos.Middle].block;

            if (voxelMesh is VoxelMeshTerrain voxelMeshTerrain)
            {
                int sideTextureId = _blockValue.Block.GetSideTextureId(_blockValue, BlockFace.Top, 0);
                int sideTextureId2 = _blockValue.Block.GetSideTextureId(_blockValue, _face, 0);
                int submesh = voxelMeshTerrain.FindOrCreateSubMesh((sideTextureId << 16) | sideTextureId2, -1, -1);

                GetTerrainVertexData(sideTextureId2, out Color color, out Vector2 uv, out Vector2 uv2, out Vector2 uv3, out Vector2 uv4);

                RenderTerrainQuad(voxelMeshTerrain, _vertices[0], _vertices[1], _vertices[2], _vertices[3], color, uv, uv2, uv3, uv4, submesh);
            }
            else
            {
                Color color = Lighting.ToColor(sun, blocklight, VoxelMesh.BlockFaceToColor(_face));
                Rect uVRect = _blockValue.Block.getUVRectFromSideAndMetadata(meshIndex, _face, _vertices, _blockValue);
                voxelMesh.AddQuadWithCracks(_vertices[0], color, _vertices[1], color, _vertices[2], color, _vertices[3], color, uVRect, WorldConstants.MapDamageToUVRect(_blockValue), false);
            }

            if (_blockValue.hasdecal && _blockValue.decalface == _face)
            {
                UVRectTiling uVRectTiling = MeshDescription.meshes[4].textureAtlas.uvMapping[500 + _blockValue.decaltex];
                Utils.MoveInBlockFaceDirection(_vertices, _face, 0.02f);
                _meshes[4].AddQuadWithCracks(_vertices[0], Color.white, _vertices[1], Color.white, _vertices[2], Color.white, _vertices[3], Color.white, uVRectTiling.uv, WorldConstants.uvRectZero, false);
            }
        }

        public override void renderFull(Vector3i _worldPos, BlockValue _blockValue, Vector3 _drawPos, Vector3[] _vertices, LightingAround _lightingAround, TextureFullArray _textureFullArray, VoxelMesh[] _meshes, MeshPurpose _purpose = MeshPurpose.World)
        {
            byte sun = _lightingAround[LightingAround.Pos.Middle].sun;
            byte blocklight = _lightingAround[LightingAround.Pos.Middle].block;
            byte meshIndex = _blockValue.Block.MeshIndex;
            VoxelMesh obj = _meshes[meshIndex];
            if (obj == null)
            {
                return;
            }

            if (_vertices == null)
            {
                v[0] = new Vector3(_drawPos.x, _drawPos.y, _drawPos.z);
                v[1] = new Vector3(_drawPos.x, _drawPos.y + 1f, _drawPos.z);
                v[2] = new Vector3(_drawPos.x + 1f, _drawPos.y + 1f, _drawPos.z);
                v[3] = new Vector3(_drawPos.x + 1f, _drawPos.y, _drawPos.z);
                v[4] = new Vector3(_drawPos.x, _drawPos.y, _drawPos.z + 1f);
                v[5] = new Vector3(_drawPos.x, _drawPos.y + 1f, _drawPos.z + 1f);
                v[6] = new Vector3(_drawPos.x + 1f, _drawPos.y + 1f, _drawPos.z + 1f);
                v[7] = new Vector3(_drawPos.x + 1f, _drawPos.y, _drawPos.z + 1f);
            }
            else
            {
                v[0] = new Vector3(_drawPos.x, _drawPos.y, _drawPos.z) + _vertices[0];
                v[1] = new Vector3(_drawPos.x, _drawPos.y + 1f, _drawPos.z) + _vertices[1];
                v[2] = new Vector3(_drawPos.x + 1f, _drawPos.y + 1f, _drawPos.z) + _vertices[2];
                v[3] = new Vector3(_drawPos.x + 1f, _drawPos.y, _drawPos.z) + _vertices[3];
                v[4] = new Vector3(_drawPos.x, _drawPos.y, _drawPos.z + 1f) + _vertices[4];
                v[5] = new Vector3(_drawPos.x, _drawPos.y + 1f, _drawPos.z + 1f) + _vertices[5];
                v[6] = new Vector3(_drawPos.x + 1f, _drawPos.y + 1f, _drawPos.z + 1f) + _vertices[6];
                v[7] = new Vector3(_drawPos.x + 1f, _drawPos.y, _drawPos.z + 1f) + _vertices[7];
            }

            if (obj is VoxelMeshTerrain voxelMeshTerrain)
            {
                int topTex = _blockValue.Block.GetSideTextureId(_blockValue, BlockFace.Top, 0);

                void RenderSide(Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, BlockFace face)
                {
                    int sideTex = _blockValue.Block.GetSideTextureId(_blockValue, face, 0);
                    int submesh = voxelMeshTerrain.FindOrCreateSubMesh((topTex << 16) | sideTex, -1, -1);
                    GetTerrainVertexData(sideTex, out Color color, out Vector2 uv, out Vector2 uv2, out Vector2 uv3, out Vector2 uv4);
                    RenderTerrainQuad(voxelMeshTerrain, v0, v1, v2, v3, color, uv, uv2, uv3, uv4, submesh);
                }

                RenderSide(v[0], v[3], v[2], v[1], BlockFace.South);
                RenderSide(v[7], v[4], v[5], v[6], BlockFace.North);
                RenderSide(v[4], v[0], v[1], v[5], BlockFace.West);
                RenderSide(v[3], v[7], v[6], v[2], BlockFace.East);
                RenderSide(v[1], v[2], v[6], v[5], BlockFace.Top);
                RenderSide(v[4], v[7], v[3], v[0], BlockFace.Bottom);
            }
            else
            {
                obj.AddBlockSide(v[0], v[3], v[2], v[1], _blockValue, VoxelMesh.COLOR_SOUTH, BlockFace.South, sun, blocklight, meshIndex);
                obj.AddBlockSide(v[7], v[4], v[5], v[6], _blockValue, VoxelMesh.COLOR_NORTH, BlockFace.North, sun, blocklight, meshIndex);
                obj.AddBlockSide(v[4], v[0], v[1], v[5], _blockValue, VoxelMesh.COLOR_WEST, BlockFace.West, sun, blocklight, meshIndex);
                obj.AddBlockSide(v[3], v[7], v[6], v[2], _blockValue, VoxelMesh.COLOR_EAST, BlockFace.East, sun, blocklight, meshIndex);
                obj.AddBlockSide(v[1], v[2], v[6], v[5], _blockValue, VoxelMesh.COLOR_TOP, BlockFace.Top, sun, blocklight, meshIndex);
                obj.AddBlockSide(v[4], v[7], v[3], v[0], _blockValue, VoxelMesh.COLOR_BOTTOM, BlockFace.Bottom, sun, blocklight, meshIndex);
            }
        }
    }
}
