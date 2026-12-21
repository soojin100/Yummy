public enum CustomerState
{
    Enter,          // 레스토랑 입장
    FindSeat,       // 좌석 탐색
    MoveToSeat,     // 좌석으로 이동
    Seated,         // 착석
    WaitingFood,    // 음식 대기
    Eating,         // 식사
    MoveToCounter,  // 계산대로 이동
    Paying,         // 결제
    Exit            // 퇴장
}
