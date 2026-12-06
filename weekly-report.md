## 1주차 (10/27 화 ~ 11/2 월)

### 수행 작업
- [x] 바람 블록 추가: `WindObject`, `WindLaneCell`, 칸 수 지정 임시 이동 → [9cc829e](https://github.com/seongjpg/PIONEER/commit/9cc829e)

### 작업 결과 및 증빙
- 진행 상태: 완료

### 문제점 및 해결
- 작성 예정

### 다음 주 계획
- 단조 블록(`ForgeObject`)과 쇠 공 재질 추가

---

## 2주차 (11/3 화 ~ 11/9 월)

### 수행 작업
- [x] 단조 블록(`ForgeObject`)·쇠 공 재질 추가
- [x] 한 칸 바람 블록(`WindCellObject`) 추가, 바람 프리팹 Trigger 수정
- 위 작업은 커밋 한 건입니다. → [b1bf832](https://github.com/seongjpg/PIONEER/commit/b1bf832)

### 작업 결과 및 증빙
- 머지: [72872d7](https://github.com/seongjpg/PIONEER/commit/72872d7) (`origin/main`을 `feature/forge-block`에 병합)
- 진행 상태: 완료

### 문제점 및 해결
- 바람 프리팹의 Trigger 동작 오류를 수정했습니다.

### 다음 주 계획
- 작성 예정

---

## 4주차 (11/17 화 ~ 11/23 월)

### 수행 작업
- [x] UI 아이콘과 텍스처 가져오기 설정 추가 → [0e1f19a](https://github.com/seongjpg/PIONEER/commit/0e1f19a)
- [x] W4 맵 제작 시작 → [8b03cd7](https://github.com/seongjpg/PIONEER/commit/8b03cd7)
- [x] UI 단계 2~10 구현: 인게임 HUD, 서랍, 배치 미리보기, 월드·맵 선택, 테마 색 → [8f2d901](https://github.com/seongjpg/PIONEER/commit/8f2d901)
- [x] UI 리뷰 반영: 월드 카드 참조 누락 방어, 미리보기의 매 프레임 할당 제거, 선택 해제 이벤트 중복 제거 → [cad34af](https://github.com/seongjpg/PIONEER/commit/cad34af)
- [x] 배치 오브젝트 선택·이동·삭제 아이콘 추가, 길게 누르기 이동 제거 → [11d49f9](https://github.com/seongjpg/PIONEER/commit/11d49f9)
- [x] 반사판 회전 아이콘 추가 (`Rotate90Object`, `RotateReflector`) → [03cb920](https://github.com/seongjpg/PIONEER/commit/03cb920)
- [x] W4 맵 정리: 00401~00406 수정, 00407~00415 삭제, 맵 바닥 생성물 추가 → [a50f5ce](https://github.com/seongjpg/PIONEER/commit/a50f5ce)

### 작업 결과 및 증빙
- PR: [#28](https://github.com/seongjpg/PIONEER/pull/28) (UI-Setting → main, 11/23 머지)
- 머지: [5ca1a3a](https://github.com/seongjpg/PIONEER/commit/5ca1a3a) (W4 병합, 월드 4는 W4 기준)
- 진행 상태: 완료

### 문제점 및 해결
- UI 리뷰에서 지적된 월드 카드 참조 누락, 프레임당 메모리 할당, 이벤트 중복을 수정했습니다.
- W4 맵이 UI 브랜치와 충돌하는 문제는 W4 기준으로 병합해 해결했습니다.

### 다음 주 계획
- W4 맵 추가 제작, 배치 오브젝트 조작 개선, UI 정리

---

## 5주차 (11/24 화 ~ 11/30 월)

### 수행 작업
- [x] 배치 오브젝트 조작 개선: 선택 중 미리보기, 바로 끌어 옮기기, 옮기면 선택 해제, 더블탭 삭제, Setup Selection Actions 메뉴 삭제 → [b253b30](https://github.com/seongjpg/PIONEER/commit/b253b30)
- [x] W4 맵 00401~00410 제작, 풀이 씬 `S_W_004`, 바닥 생성물, 빌드 설정 → [9386bbd](https://github.com/seongjpg/PIONEER/commit/9386bbd)
- [x] W4 맵 00411~00415 추가, 00404 수정, 풀이 씬 `S_00411`~`S_00415` → [89bee63](https://github.com/seongjpg/PIONEER/commit/89bee63)
- [x] UI 정리: 서랍 기본 펼침, 합계 배지 삭제, 슬롯 56 크기, 영어 문구, Stage 맵 번호, Title 4:3 겹침 수정 → [b6c3479](https://github.com/seongjpg/PIONEER/commit/b6c3479)
- [x] 타이틀·설정·일시정지·클리어 UI 개편, 공 방향 선택, 선택 오브젝트 조작 개선 → [10bbf1d](https://github.com/seongjpg/PIONEER/commit/10bbf1d)
- [x] 테스트 월드(`W_001_TEST`) 삭제, W_002 정답 씬 폴더명을 `S_W_002`로 통일 → [fad5ce5](https://github.com/seongjpg/PIONEER/commit/fad5ce5)
- [x] UI 수정 요청 반영: 타이틀 기준 색, 꺾쇠 화살표, 공 방향 화살표를 배치 타일 기준(격자 방향·원근 크기)으로 변경, 스테이지 글자 정렬·흰색, 월드 선택 좌우 화살표 애니메이션 제거, 버튼 배경 제거 → [eada983](https://github.com/seongjpg/PIONEER/commit/eada983), [06dca4d](https://github.com/seongjpg/PIONEER/commit/06dca4d)

### 작업 결과 및 증빙
- PR:
  - [#33](https://github.com/seongjpg/PIONEER/pull/33) (11/25 머지)
  - [#37](https://github.com/seongjpg/PIONEER/pull/37) (11/27 머지)
  - 11/30 커밋은 `UI-Setting` 브랜치에 있고, PR은 확인되지 않았습니다.
- 진행 상태: 11/27까지 main에 반영됨. 11/30 UI 수정분은 PR 대기

### 문제점 및 해결
- Title 화면이 4:3 비율에서 겹치는 문제를 수정했습니다.
- 공 방향 화살표 기준이 맞지 않는 문제는 배치 타일 기준으로 변경했습니다.

### 다음 주 계획
- 11/30 UI 수정분 PR 생성 및 머지
- W4 맵 검수, UI 추가 요청 반영
