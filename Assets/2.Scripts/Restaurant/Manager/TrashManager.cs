
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

public class TrashManager : MonoBehaviour
{
    [Header("쓰레기 설정")]
    [SerializeField] private GameObject trashPrefab;

    [Header("생성 설정")]
    [SerializeField] private float spawnInterval = 20f;
    [SerializeField] private int maxTrashCount = 20;
    [SerializeField] private float randomRotation = 360f;

    [Header("청결도 설정")]
    [SerializeField] private float cleanlinessPenalty = 5f;

    [Header("연결")]
    [SerializeField] private CleanlinessManager cleanlinessManager;

    private readonly List<TrashObject> trashList =
        new List<TrashObject>();

    private float spawnTimer;

    private NavMeshTriangulation triangulation;
    private float[] triangleAreas;
    private float totalArea;

    public int CurrentTrashCount => trashList.Count;

    private void Start()
    {
        RefreshNavMeshData();

        int initialTrashCount = Mathf.RoundToInt(
            (100f - cleanlinessManager.CurrentCleanliness)
            / cleanlinessPenalty
        );

        for (int i = 0; i < initialTrashCount; i++)
        {
            SpawnTrash(false);
        }

        // 실제 생성된 쓰레기 개수로 청결도 계산
        cleanlinessManager.SetCleanliness(
            100f - trashList.Count * cleanlinessPenalty
        );

        Debug.Log(
            $"초기 쓰레기: {trashList.Count}개 / 청결도: {cleanlinessManager.CurrentCleanliness}"
        );
    }

    private void Update()
    {
        spawnTimer += Time.deltaTime;

        if (spawnTimer >= spawnInterval)
        {
            spawnTimer = 0f;
            SpawnTrash();
        }
    }

    // NavMesh 삼각형 데이터 가져오기
    private void RefreshNavMeshData()
    {
        triangulation = NavMesh.CalculateTriangulation();

        int triangleCount = triangulation.indices.Length / 3;

        triangleAreas = new float[triangleCount];
        totalArea = 0f;

        for (int i = 0; i < triangleCount; i++)
        {
            Vector3 a = triangulation.vertices[
                triangulation.indices[i * 3]];

            Vector3 b = triangulation.vertices[
                triangulation.indices[i * 3 + 1]];

            Vector3 c = triangulation.vertices[
                triangulation.indices[i * 3 + 2]];

            float area = Vector3.Cross(
                b - a,
                c - a
            ).magnitude * 0.5f;

            triangleAreas[i] = area;
            totalArea += area;
        }
    }

    // NavMesh 위 랜덤 위치 계산
    private bool TryGetRandomNavMeshPosition(
        out Vector3 position)
    {
        position = Vector3.zero;

        if (triangleAreas == null || totalArea <= 0f)
            RefreshNavMeshData();

        if (triangleAreas == null || totalArea <= 0f)
            return false;

        float randomArea = Random.Range(0f, totalArea);
        int selectedTriangle = -1;

        for (int i = 0; i < triangleAreas.Length; i++)
        {
            randomArea -= triangleAreas[i];

            if (randomArea <= 0f)
            {
                selectedTriangle = i;
                break;
            }
        }

        if (selectedTriangle < 0)
            selectedTriangle = triangleAreas.Length - 1;

        int index = selectedTriangle * 3;

        Vector3 a = triangulation.vertices[
            triangulation.indices[index]];

        Vector3 b = triangulation.vertices[
            triangulation.indices[index + 1]];

        Vector3 c = triangulation.vertices[
            triangulation.indices[index + 2]];

        // 삼각형 내부에서 균일하게 랜덤 위치 선택
        float r1 = Random.value;
        float r2 = Random.value;

        if (r1 + r2 > 1f)
        {
            r1 = 1f - r1;
            r2 = 1f - r2;
        }

        Vector3 randomPosition =
            a + r1 * (b - a) + r2 * (c - a);

        // 실제 NavMesh 위치인지 확인
        if (NavMesh.SamplePosition(
            randomPosition,
            out NavMeshHit hit,
            0.5f,
            NavMesh.AllAreas))
        {
            position = hit.position;
            return true;
        }

        return false;
    }

    // 쓰레기 생성
    public void SpawnTrash()
    {
        SpawnTrash(true);
    }

    private void SpawnTrash(bool decreaseCleanliness)
    {
        if (trashPrefab == null)
            return;

        RemoveNullTrash();

        if (trashList.Count >= maxTrashCount)
            return;

        if (!TryGetRandomNavMeshPosition(out Vector3 spawnPosition))
            return;

        Quaternion rotation = Quaternion.Euler(
            0f,
            Random.Range(0f, randomRotation),
            0f
        );

        GameObject obj = Instantiate(
            trashPrefab,
            spawnPosition,
            rotation
        );

        TrashObject trash = obj.GetComponent<TrashObject>();

        if (trash == null)
            trash = obj.AddComponent<TrashObject>();

        trashList.Add(trash);

        if (decreaseCleanliness && cleanlinessManager != null)
        {
            cleanlinessManager.ChangeCleanliness(-cleanlinessPenalty);
        }
    }

    // 가장 가까운 쓰레기 찾기
    public TrashObject GetNearestTrash(Vector3 position)
    {
        RemoveNullTrash();

        TrashObject nearestTrash = null;
        float nearestDistance = float.MaxValue;

        foreach (TrashObject trash in trashList)
        {
            if (trash == null || trash.IsReserved)
                continue;

            float distance = Vector3.Distance(
                position,
                trash.transform.position
            );

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestTrash = trash;
            }
        }

        return nearestTrash;
    }

    // 청소 완료
    public void CleanTrash(
        TrashObject trash,
        EmployeeController employee)
    {
        if (trash == null)
            return;

        // 이미 관리 목록에서 제거된 쓰레기인지 확인
        if (!trashList.Remove(trash))
            return;

        trash.ReleaseReservation(employee);

        // 쓰레기 오브젝트 제거
        trash.RemoveTrash();

        // 청결도 회복
        if (cleanlinessManager != null)
        {
            if (trashList.Count == 0)
            {
                // 쓰레기가 하나도 없으면 청결도 100
                cleanlinessManager.SetCleanliness(100f);
            }
            else
            {
                // 청소한 쓰레기만큼 청결도 회복
                cleanlinessManager.ChangeCleanliness(
                    cleanlinessPenalty
                );
            }
        }

        Debug.Log(
            $"청소 완료 / 남은 쓰레기: {trashList.Count}개"
        );
    }

    // 파괴된 쓰레기 정리
    private void RemoveNullTrash()
    {
        trashList.RemoveAll(trash => trash == null);

        if (trashList.Count == 0 &&
            cleanlinessManager != null)
        {
            cleanlinessManager.SetCleanliness(100f);
        }
    }
}
