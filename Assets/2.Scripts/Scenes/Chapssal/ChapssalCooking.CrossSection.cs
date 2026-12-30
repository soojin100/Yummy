using System.Collections.Generic;
using UnityEngine;

namespace Oisiku
{
    public sealed partial class ChapssalCooking
    {
        // 추가: 한정선의 두 반쪽이 같은 단면 메시를 공유한다.
        private readonly List<Mesh> sectionMeshes = new List<Mesh>();
        private Transform leftHalf, rightHalf;
        private float opening;

        private void SplitChapssal()
        {
            dough.gameObject.SetActive(false);
            filling.gameObject.SetActive(false);
            shapingFruit.gameObject.SetActive(false);
            face.SetActive(false);
            leftHalf = new GameObject("Left half").transform;
            leftHalf.SetParent(board, false);
            BuildSection(recipe.ID == 1008, AddBoardLayer);
            rightHalf = Object.Instantiate(leftHalf, board, false);
            rightHalf.name = "Right half";
            opening = 0;
            guide.text = recipe.ID == 1008 ? "한정선 딸기" : "한정선 샤인머스켓";
            rating.text = "반으로 자르는 중";
            PositionHalves();
        }

        // 추가: 작업대와 운반·진열 모델이 동일한 과일과 크림 단면을 사용한다.
        internal static void BuildSection(bool berry, System.Action<Mesh, Color> add)
        {
            void SectionLayer(string label, Color color, float width, float height,
                float depth, bool shell = false, float offset = 0)
            {
                add(SectionMesh(label, width, height, depth, shell, offset, berry), color);
            }

            SectionLayer("찹쌀떡", Color.white, .155f, .155f, 0, true);
            SectionLayer("Yogurt", YogurtColor, .13f, .13f, .001f);
            if (berry)
            {
                SectionLayer("Strawberry", new Color(.82f, .025f, .045f), .081f, .103f, .002f);
                SectionLayer("Flesh", new Color(1f, .23f, .24f), .069f, .09f, .003f);
                SectionLayer("Core", new Color(1f, .75f, .64f), .026f, .066f, .004f, false, .018f);
            }
            else
            {
                SectionLayer("Skin", new Color(.4f, .68f, .055f), .084f, .1f, .002f);
                SectionLayer("Pulp", new Color(.77f, .93f, .32f), .076f, .092f, .003f);
                SectionLayer("Core", new Color(.93f, .98f, .62f), .036f, .055f, .004f);
            }
        }

        // 추가: 로컬 -Z가 절단면의 바깥 방향이다. 딸기는 아래쪽 폭을 좁힌다.
        private static Mesh SectionMesh(string label, float width, float height,
            float depth, bool shell, float offset, bool berry)
        {
            const int sides = 48;
            int rings = shell ? 12 : 1;
            var vertices = new Vector3[1 + sides * rings + (shell ? 1 : 0)];
            var triangles = new int[sides * (1 + 2 * (rings - 1) + (shell ? 1 : 0)) * 3];
            vertices[0] = new Vector3(0, offset, -depth);
            int t = 0;
            for (int r = 0; r < rings; r++)
            {
                float angle = r * Mathf.PI / (2 * rings);
                float radius = Mathf.Cos(angle);
                for (int i = 0; i < sides; i++)
                {
                    float a = i * 2 * Mathf.PI / sides;
                    float y = Mathf.Sin(a);
                    float taper = berry && depth >= .002f ? 1 + .36f * y : 1;
                    int k = 1 + r * sides + i;
                    int next = 1 + r * sides + (i + 1) % sides;
                    vertices[k] = new Vector3(width * radius * Mathf.Cos(a) * taper,
                        offset + height * radius * y, width * Mathf.Sin(angle) - depth);
                    if (r == 0)
                    {
                        triangles[t++] = 0; triangles[t++] = next; triangles[t++] = k;
                    }
                    else
                    {
                        triangles[t++] = k - sides; triangles[t++] = next - sides; triangles[t++] = k;
                        triangles[t++] = k; triangles[t++] = next - sides; triangles[t++] = next;
                    }
                }
            }
            if (shell)
            {
                int pole = vertices.Length - 1;
                vertices[pole] = Vector3.forward * width;
                for (int i = 0; i < sides; i++)
                {
                    triangles[t++] = pole - sides + i;
                    triangles[t++] = pole - sides + (i + 1) % sides;
                    triangles[t++] = pole;
                }
            }
            var mesh = new Mesh { name = label, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void AddBoardLayer(Mesh mesh, Color color)
        {
            sectionMeshes.Add(mesh);
            var part = new GameObject(mesh.name) { layer = dough.gameObject.layer };
            part.transform.SetParent(leftHalf, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var surface = part.AddComponent<MeshRenderer>();
            surface.sharedMaterial = dough.GetComponent<Renderer>().sharedMaterial;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            surface.SetPropertyBlock(block);
        }

        private bool ShowCrossSection(bool clicked)
        {
            if (opening >= 1) return clicked;
            opening = Mathf.MoveTowards(opening, 1f, Time.deltaTime / .65f);
            PositionHalves();
            if (opening >= 1) rating.text = "클릭해서 마무리";
            return false;
        }

        private void PositionHalves()
        {
            float p = Mathf.SmoothStep(0, 1, opening);
            Vector3 center = Vector3.up * .155f;
            Vector3 towardView = board.InverseTransformDirection(view.transform.position -
                board.TransformPoint(center)).normalized;
            PositionHalf(leftHalf, 1, p, center, towardView);
            PositionHalf(rightHalf, -1, p, center, towardView);
        }

        private static void PositionHalf(Transform half, int sign, float p, Vector3 center, Vector3 towardView)
        {
            Vector3 normal = Vector3.Slerp(Vector3.right * sign, towardView, p);
            half.localPosition = center - Vector3.right * (sign * .173f * p);
            half.localRotation = Quaternion.LookRotation(-normal, Vector3.up);
        }

        private void ClearHalves()
        {
            if (!leftHalf) return;
            Object.Destroy(leftHalf.gameObject);
            Object.Destroy(rightHalf.gameObject);
            foreach (Mesh mesh in sectionMeshes) Object.Destroy(mesh);
            sectionMeshes.Clear();
            leftHalf = rightHalf = null;
            dough.gameObject.SetActive(true);
            filling.gameObject.SetActive(true);
        }
    }
}
