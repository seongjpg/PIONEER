// 역할: Title 씬의 모든 View 입력을 받아 TitleModel을 갱신하고 화면을 전환한다.
// 의존: TitleModel, TitleView, SettingsView, WorldSelectView, MapSelectView, GameManager
// 비고: Title 씬의 유일한 Controller이며 현재 패널 전환도 여기서 처리한다.
using System;
using UnityEngine;

namespace Pioneer.UI
{
    // Title 씬 단일 Controller
    public class TitleUIController : MonoBehaviour
    {
        [SerializeField] private TitleView _titleView;
        [SerializeField] private SettingsView _settingsView;
        [SerializeField] private WorldSelectView _worldSelectView;
        [SerializeField] private MapSelectView _mapSelectView;

        private TitleModel _model;

        // 모델 생성과 참조 캐싱
        private void Awake() { }

        // View·Model 이벤트 구독
        private void OnEnable() { }

        // View·Model 이벤트 구독 해제
        private void OnDisable() { }

        // 맵 선택 복귀 요청이 있으면 해당 월드 맵 선택을, 없으면 타이틀을 띄운다
        private void Start() { }

        // 타이틀 화면만 표시한다
        private void ShowTitle() => throw new NotImplementedException();

        // 월드 선택 화면을 갱신해 표시한다
        private void ShowWorldSelect() => throw new NotImplementedException();

        // 해당 월드의 맵 선택 화면을 갱신해 표시한다
        private void ShowMapSelect(int worldIndex) => throw new NotImplementedException();

        // 시작하기 버튼 처리
        private void HandleStartClicked() => throw new NotImplementedException();

        // 설정 열기 처리
        private void HandleSettingsClicked() => throw new NotImplementedException();

        // 게임 종료 처리
        private void HandleQuitClicked() => throw new NotImplementedException();

        // 설정 닫기 처리
        private void HandleSettingsClosed() => throw new NotImplementedException();

        // 마스터 볼륨 변경 처리
        private void HandleMasterVolumeChanged(float volume) => throw new NotImplementedException();

        // 효과음 볼륨 변경 처리
        private void HandleSfxVolumeChanged(float volume) => throw new NotImplementedException();

        // 배경음 볼륨 변경 처리
        private void HandleBgmVolumeChanged(float volume) => throw new NotImplementedException();

        // 월드 카드 선택 처리
        private void HandleWorldSelected(int worldIndex) => throw new NotImplementedException();

        // 타이틀로 돌아가기 처리
        private void HandleBackToTitle() => throw new NotImplementedException();

        // 맵 타일 선택 처리
        private void HandleMapSelected(int mapIndex) => throw new NotImplementedException();

        // 월드 선택으로 돌아가기 처리
        private void HandleBackToWorld() => throw new NotImplementedException();
    }
}
