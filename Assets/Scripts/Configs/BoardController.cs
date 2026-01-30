using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CollapseBlast
{
    public class BoardController : MonoBehaviour
    {
        int[] spawnRankPerCol = new int[BoardModel.MaxCols];

        public BoardConfigSO boardConfig;
        public SpriteSetSO spriteSet;

        Dictionary<BlockView, Coroutine> moveRoutines = new Dictionary<BlockView, Coroutine>(256);

        public SpriteMask boardMask;

        public BlockView blockPrefab;
        public BlockView boxPrefab;

        public Transform cellsParent;
        public Camera cam;
        public Transform boardRoot;   
        [Range(0.5f, 1.2f)] public float boardScale = 0.5f; 

        BlockView[] shuffleTmpViews = new BlockView[BoardModel.MaxCells];
        int[] shuffleTmpTo = new int[BoardModel.MaxCells];
        int shuffleCount;
        bool isShuffling;
        const int SortRowMul = 100; 
        [Range(0f, 1f)]
        public float screenFill = 0.95f;   
        private float effectiveCellSize;   

        public float fallCellsPerSecond = 12f;
        public float spawnStartExtraRows = 2.0f;

        BoardModel model;

        BlockView[] views;

        BlockView[] viewAt;

        Stack<BlockView> pool = new Stack<BlockView>(256);

        List<BoardModel.Move> moves = new List<BoardModel.Move>(256);
        List<BoardModel.Spawn> spawns = new List<BoardModel.Spawn>(256);

        int activeMoving = 0;

        int[] tempGroup;

        void Start()
        {
            if (cam == null) cam = Camera.main;

            model = new BoardModel();
            Load(boardConfig);
        }

        public void Load(BoardConfigSO cfg)
        {
            if (cfg == null)
            {
                Debug.LogError("BoardConfig is null!");
                return;
            }

            boardConfig = cfg;

            model.Configure(boardConfig);
            model.RandomFill(boardConfig.boxChance, boardConfig.useSeed, boardConfig.seed);

            ComputeCellSizeToFitScreen();


            tempGroup = new int[BoardModel.MaxCells];
            pool.Clear();

            SpawnViews();

            model.RecomputeIconTiers();
            ApplySprites();
            SnapAllToGrid();
            LogBoardPixelSize();


            Debug.Log($"Loaded {cfg.name} => {cfg.rows}x{cfg.cols} K={cfg.colorCount} A/B/C={cfg.A}/{cfg.B}/{cfg.C}");
        }

        void SpawnViews()
        {
            // temizle
            for (int i = cellsParent.childCount - 1; i >= 0; i--)
                Destroy(cellsParent.GetChild(i).gameObject);

            views = new BlockView[BoardModel.MaxCells];
            viewAt = views; 
            Vector2 origin = Origin();

            for (int i = 0; i < model.cellCount; i++)
            {
                int r = i / model.cols;
                int c = i % model.cols;

                Vector2 pos = origin + new Vector2(c * effectiveCellSize, r * effectiveCellSize);

                bool isBox = model.cells[i] == BoardModel.Box;
                var prefab = isBox ? boxPrefab : blockPrefab;

                var v = Instantiate(prefab, pos, Quaternion.identity, cellsParent);
                v.idx = i;
                v.isMoving = false; // ✅ NEW
                ApplySorting(v, i);   // ✅ EKLE


                views[i] = v;
            }
        }

        void ApplySprites()
        {
            int k = model.K;

            for (int i = 0; i < model.cellCount; i++)
            {
                var v = viewAt[i];
                int cell = model.cells[i];

                if (cell == BoardModel.Empty)
                {
                    if (v != null)
                    {
                        viewAt[i] = null;
                        ReturnToPool(v);
                    }
                    continue;
                }

                if (cell == BoardModel.Moving)
                    continue;

                if (v == null)
                {
                    bool isBox = (cell == BoardModel.Box);
                    var prefab = isBox ? boxPrefab : blockPrefab;

                    v = Instantiate(prefab, PosOf(i), Quaternion.identity, cellsParent);
                    v.idx = i;
                    v.isMoving = false;
                    viewAt[i] = v;
                }

                if (cell == BoardModel.Box)
                {
                    v.SetSprite(spriteSet.GetBoxSprite(model.boxHp[i]), effectiveCellSize);
                }
                else
                {
                    var tier = (IconTier)model.iconTier[i];
                    v.SetSprite(spriteSet.GetColorSprite(cell, tier, k), effectiveCellSize);
                }
            }
        }

Vector2 Origin()
{
    float w = model.cols * effectiveCellSize;
    float h = model.rows * effectiveCellSize;

    Vector2 center = boardRoot != null ? (Vector2)boardRoot.position : Vector2.zero;

    return center + new Vector2(
        -w * 0.5f + effectiveCellSize * 0.5f,
        -h * 1.04f + effectiveCellSize * 0.5f
    );
}


        Vector3 PosOf(int idx)
        {
            int r = idx / model.cols;
            int c = idx % model.cols;
            Vector2 origin = Origin();
            return origin + new Vector2(c * effectiveCellSize, r * effectiveCellSize);
        }

        public void OnTileClicked(BlockView v)
        {
            if (isShuffling) return;

            
            if (v == null) return;

            model.CommitAllMoving();
            model.RecomputeIconTiers();
            ApplySprites();

            // deadlock control
            if (!model.HasAnyMove())
            {
                moves.Clear();
                model.PlanDeadlockShuffleMoves(moves, boardConfig.useSeed, boardConfig.seed);

                StartShuffleMoves(moves);
                return;
            }


            // falling/moving
            if (v.isMoving) return;

            int idx = v.idx;
            int cell = model.cells[idx];

            if (cell == BoardModel.Box)
            {
                Debug.Log("Clicked BOX");
                return;
            }

            if (cell < 0) return;

            int groupCount = model.CollectGroup(idx, tempGroup);
            if (groupCount < 2)
            {
                int size = groupCount;
                var tier = boardConfig.GetTier(size);
                Debug.Log($"Not blastable. size={size} tier={tier}");
                return;
            }

            // 1) view'ları kaldır (pool'a at)
            for (int i = 0; i < groupCount; i++)
            {
                int gIdx = tempGroup[i];
                var gv = viewAt[gIdx];
                if (gv != null)
                {
                    viewAt[gIdx] = null;
                    ReturnToPool(gv);
                }
            }

            // 2) model blast uygula (box damage dahil)
            if (model.BlastAt(idx, out int blasted))
            {
                CleanupViewsForEmpties();
                // Box HP değiştiyse hemen güncelle
                RefreshBoxesOnly();

                // ✅ NEW: gravity+refill planı çıkar
                moves.Clear();
                spawns.Clear();
                model.PlanGravityAndRefill(moves, spawns);
                StartMovesAndSpawns(moves, spawns);

         

                Debug.Log($"BLAST! removed={blasted}");
            }
        }

        // ✅ NEW: box sprite'larını güncelle
        void RefreshBoxesOnly()
        {
            for (int i = 0; i < model.cellCount; i++)
            {
                if (model.cells[i] != BoardModel.Box) continue;

                var v = viewAt[i];
                if (v == null) continue;

                v.SetSprite(spriteSet.GetBoxSprite(model.boxHp[i]), effectiveCellSize);
            }
        }

        // ✅ NEW: pool helpers
        BlockView GetViewFromPool()
        {
            if (pool.Count > 0)
            {
                var v = pool.Pop();
                v.gameObject.SetActive(true);
                v.transform.SetParent(cellsParent, true);
                v.isMoving = false;
                return v;
            }

            // spawn olacaklar normal bloktur
            var nv = Instantiate(blockPrefab, Vector3.zero, Quaternion.identity, cellsParent);
            nv.isMoving = false;
            return nv;
        }

     void ReturnToPool(BlockView v)
{
    if (moveRoutines.TryGetValue(v, out var co))
    {
        StopCoroutine(co);
        moveRoutines.Remove(v);
        activeMoving = Mathf.Max(0, activeMoving - 1);
    }

    v.isMoving = false;
    v.gameObject.SetActive(false);
    pool.Push(v);
}


        // ✅ NEW: move/spawn animasyonu başlat
        void StartMovesAndSpawns(List<BoardModel.Move> mv, List<BoardModel.Spawn> sp)
        {
            // Moves
            for (int i = 0; i < mv.Count; i++)
            {
                var m = mv[i];

                var vv = viewAt[m.from];
                if (vv == null) continue;

                viewAt[m.from] = null;
                viewAt[m.to] = vv;

                vv.isMoving = true;
                vv.idx = m.to;
                ApplySorting(vv, m.to);  // ✅ EKLE

                Vector3 target = PosOf(m.to);
                StartOrRestartMove(vv, target, m.to, m.color);
            }

            // Spawns
            for (int c = 0; c < model.cols; c++) spawnRankPerCol[c] = 0;

            float topEdgeY = Origin().y + (model.rows - 0.5f) * effectiveCellSize;
            float baseSpawnY = topEdgeY + (spawnStartExtraRows * effectiveCellSize);

            // Spawns
            for (int i = 0; i < sp.Count; i++)
            {
                var s = sp[i];

                var vv = GetViewFromPool();
                viewAt[s.to] = vv;

                vv.isMoving = true;
                vv.idx = s.to;
                ApplySorting(vv, s.to);  // ✅ EKLE

                Vector3 target = PosOf(s.to);

                int col = s.to % model.cols;
                int rank = spawnRankPerCol[col]++; // aynı kolonda 0,1,2...

                // ✅ board'un hemen üstünden, kuyruk gibi bitişik gelsin
                float startY = baseSpawnY + rank * effectiveCellSize;
                vv.transform.position = new Vector3(target.x, startY, 0f);

                vv.SetSprite(spriteSet.GetColorSprite(s.color, IconTier.Default, model.K), effectiveCellSize);

                StartOrRestartMove(vv, target, s.to, s.color);
            }

        }

        IEnumerator AnimateTo(BlockView v, Vector3 target, int toIdx, int color)
        {
            Vector3 start = v.transform.position;
            float dist = Vector3.Distance(start, target);

            float speed = effectiveCellSize * fallCellsPerSecond;
            float dur = Mathf.Max(0.03f, dist / speed);

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / dur;
                v.transform.position = Vector3.Lerp(start, target, t);
                yield return null;
            }

            v.transform.position = target;
            v.isMoving = false;

            // ✅ NEW: modelde Moving -> gerçek renk commit
            if (model.cells[toIdx] == BoardModel.Moving)
            {
                model.cells[toIdx] = color;
                model.movingColor[toIdx] = 0;
                model.iconTier[toIdx] = 0;
            }

            activeMoving--;
            if (activeMoving == 0)
            {
                model.RecomputeIconTiers();
                ApplySprites();
                SnapAllToGrid();          

                isShuffling = false;

                if (!model.HasAnyMove())
                {
                    model.ResolveDeadlock(boardConfig.useSeed, boardConfig.seed);
                    model.RecomputeIconTiers();
                    ApplySprites();
                    SnapAllToGrid();     
                }
            }

            moveRoutines.Remove(v);

        }

        void ComputeCellSizeToFitScreen()
        {
            // Kamera world'de ne kadar alan görüyor?
            float viewH = cam.orthographicSize * 1.435f;
            float viewW = viewH * cam.aspect;

            // Board'un ekranda kaplayabileceği maksimum cellSize:
            float cellByWidth = viewW / model.cols;
            float cellByHeight = viewH / model.rows;

            effectiveCellSize = Mathf.Min(cellByWidth, cellByHeight) * screenFill * boardScale;

        }
        void CleanupViewsForEmpties()
{
    for (int i = 0; i < model.cellCount; i++)
    {
        if (model.cells[i] == BoardModel.Empty && viewAt[i] != null)
        {
            var v = viewAt[i];
            viewAt[i] = null;
            ReturnToPool(v);
        }
    }
}

void StartOrRestartMove(BlockView v, Vector3 target, int toIdx, int color)
{
    if (moveRoutines.TryGetValue(v, out var old))
    {
        StopCoroutine(old);
        moveRoutines.Remove(v);
        activeMoving = Mathf.Max(0, activeMoving - 1);
    }

    v.isMoving = true;
    v.idx = toIdx;

    activeMoving++;
    var co = StartCoroutine(AnimateTo(v, target, toIdx, color));
    moveRoutines[v] = co;
}

// void Update()
// {
//     if (Input.GetKeyDown(KeyCode.D))
//     {
//         model.CommitAllMoving();
//         model.ForceDeadlockPattern();
//         model.RecomputeIconTiers();
//         ApplySprites();

//         Debug.Log("FORCED DEADLOCK. HasAnyMove=" + model.HasAnyMove());
//     }

//     if (Input.GetKeyDown(KeyCode.S))
//     {
//         model.CommitAllMoving();
//         model.ResolveDeadlock(boardConfig.useSeed, boardConfig.seed);
//         model.RecomputeIconTiers();
//         ApplySprites();

//         Debug.Log("RESOLVED. HasAnyMove=" + model.HasAnyMove());
//     }
// }

void StartShuffleMoves(List<BoardModel.Move> mv)
{
    if (mv.Count == 0)
    {
        model.RecomputeIconTiers();
        ApplySprites();
        SnapAllToGrid(); 
        return;
    }

    isShuffling = true;

    // 1) from view'ları temp'e al
    shuffleCount = mv.Count;
    for (int i = 0; i < shuffleCount; i++)
    {
        int from = mv[i].from;
        int to = mv[i].to;

        shuffleTmpViews[i] = viewAt[from];
        shuffleTmpTo[i] = to;
    }

    // 2) from slotlarını temizle
    for (int i = 0; i < shuffleCount; i++)
    {
        int from = mv[i].from;
        viewAt[from] = null;
    }

    // 3) to slotlarına yerleştir + animasyon başlat
    for (int i = 0; i < shuffleCount; i++)
    {
        var v = shuffleTmpViews[i];
        int to = shuffleTmpTo[i];

        if (v == null) continue;

        viewAt[to] = v;
        v.idx = to;
        ApplySorting(v, to);  // ✅ EKLE

        v.isMoving = true;

        StartOrRestartMove(v, PosOf(to), to, 0); // color commit kullanmıyoruz
    }
}



void SnapAllToGrid()
{
    for (int i = 0; i < model.cellCount; i++)
    {
        var v = viewAt[i];
        if (v == null) continue;

        v.transform.position = PosOf(i); // ya da IdxToWorld(i)
        v.idx = i;
    }
}

void ApplySorting(BlockView v, int idx)
{
    if (v == null) return;

    var sr = v.GetComponent<SpriteRenderer>();
    if (sr == null) return;

    int r = idx / model.cols;
    int c = idx % model.cols;

    sr.sortingLayerName = "Blocks";

    // ✅ ÜST satır daha önde görünsün:
    sr.sortingOrder = r * SortRowMul + c;
    sr.maskInteraction = (boardMask != null)
        ? SpriteMaskInteraction.VisibleInsideMask
        : SpriteMaskInteraction.None;

}

void LogBoardPixelSize()
{
    int topRightIdx = (model.rows - 1) * model.cols + (model.cols - 1);

    Vector3 blW = PosOf(0) - new Vector3(effectiveCellSize * 0.5f, effectiveCellSize * 0.5f, 0f);
    Vector3 trW = PosOf(topRightIdx) + new Vector3(effectiveCellSize * 0.5f, effectiveCellSize * 0.5f, 0f);

    Vector3 blS = cam.WorldToScreenPoint(blW);
    Vector3 trS = cam.WorldToScreenPoint(trW);

    Debug.Log($"Board pixel size = {(trS.x - blS.x)} x {(trS.y - blS.y)}");
}





    }
}
