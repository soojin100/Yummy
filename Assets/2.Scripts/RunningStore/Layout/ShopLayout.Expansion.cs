#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

namespace Oisiku.Boxes
{
    public sealed partial class ShopLayout
    {
        bool CanEdit=>(desk.day.Phase==DayPhase.Preparation || desk.day.Phase==DayPhase.Open) && !desk.navigation.useExistingNavMesh;
        void Resize(int level)
        {
            floor.localScale=new Vector3(12,.2f,10+4*level);floor.position=new Vector3(0,-.1f,-2*level);
            backWall.position=new Vector3(0,1.6f,-5-4*level);
            foreach(var t in new[]{leftWall,rightWall})
            {
                t.position=new Vector3(t.position.x,1.6f,-2*level);
                t.localScale=new Vector3(.2f,3.2f,10+4*level);
            }
        }
        public void DrawExpansion(BoxBarUI ui)
        {
            ui.Label("Level",$"매장 {Level+1}단계     12 × {Depth} m     면적 {12*Depth} m²");
            if(Level>=2){ui.Label("Max","최대 규모에 도달했습니다.");return;}
            int cost=expansionCosts[Level];
            ui.Label("Upgrade",$"다음 단계    뒤쪽 4m 확장   /   +48 m²    {cost:N0}원");
            ui.Label("Goal",$"누적 판매 {desk.day.LifetimePieces} / {requiredPieces[Level]}조각      평판 {desk.Reputation} / {requiredReputation[Level]}");
            if(ui.Button("Expand","확장 구매")) Expand();
            ui.Label("Result",message);
        }
        internal void Expand()
        {
            if(Level>=2) return;
            int cost=expansionCosts[Level];
            if(!CanEdit) message="마감 상태 또는 고정 NavMesh 설정 확인";
            else if(!floor || !backWall || !leftWall || !rightWall) message="데모 바닥과 벽 연결 필요";
            else if(desk.day.LifetimePieces<requiredPieces[Level] || desk.Reputation<requiredReputation[Level] || desk.Balance<cost)
                message="판매량, 평판 또는 잔액 부족";
            else
            {
                Resize(Level+1);
                if(desk.navigation.Rebuild() && desk.day.Spend(cost)){Level++;message="확장 완료";}
                else {Resize(Level);Physics.SyncTransforms();message="바닥 보행 영역 갱신 실패 · 기존 매장 유지";}
            }
        }
    }
}
