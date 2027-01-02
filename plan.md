# Lilly Mod Options Organizer 계획서

## 프로젝트 정보
- PackageId: Lilly.ModOptionsOrganizer
- 대상: RimWorld 1.7
- 프로젝트: Source/Lilly.ModOptionsOrganizer.csproj
- Framework 의존성: Lilly.Framework
- 출력 DLL: Assemblies/Lilly.ModOptionsOrganizer.dll

## 목표
바닐라 모드 옵션 진입 버튼과 각 모드가 제공하는 원본 설정 UI를 유지하면서, 별도의 확장형 Organizer 화면에서 설정 항목을 탐색·분류·검색·정렬한다.

## 요구사항 및 상태
| ID | 요구사항 | 상태 | 수용 기준 |
|---|---|---|---|
| R-01 | 바닐라 Mod Options 버튼 아래 별도 Organizer 진입 항목 | [~] | 기본 버튼과 동작 유지, 별도 항목 표시 |
| R-02 | 바닐라 창의 2.5배 목표 크기와 화면 제한 | [~] | 900×700 기준 최대 2250×1750, 화면 밖으로 나가지 않음 |
| R-03 | 좌측 계층 카테고리 및 하위 카테고리 | [~] | 접기/펼치기, 추가·이름 변경·삭제 |
| R-04 | 모드별 다중 카테고리 소속 | [~] | 일반 드롭은 추가, Shift 드롭은 이동 |
| R-05 | 카드 그리드와 반응형 열 수 | [~] | 기본 밀도는 확장 화면에서 4열 목표 |
| R-06 | 즐겨찾기, 최근 사용, 숨김, 사용자 표시 이름 | [~] | PackageId 기준 저장 및 복원 |
| R-07 | 작성자·출처·태그 그룹화, 정렬, 태그 OR/AND 필터 | [~] | 그룹화와 카테고리 소속 독립 |
| R-08 | 기존 각 모드 설정 UI 열기 | [~] | 선택한 모드의 원본 설정 UI를 연다 |
| R-09 | 대량 목록 최적화 | [~] | 보이는 카드 행만 렌더링하고 키 조회 캐시 사용 |
| R-10 | Release 빌드와 DLL 저장소 반영 | [~] | Windows .NET SDK 10 빌드 후 성공 DLL만 Assemblies/에 커밋 |
| R-11 | Framework 게임 메뉴 즐겨찾기 연동 | [~] | PackageId 기반 설정 바로가기 등록, 기존 즐겨찾기 기본값 이전, 메뉴 편집과 Organizer 별표/즐겨찾기 보기 동기화 |

## 설계 경계
- Organizer 설정은 Organizer 자체 ModSettings에 저장한다.
- 설치된 모드의 PackageId를 지속 식별자로 사용한다.
- 원본 모드의 SettingsCategory, About.xml, 설정 데이터는 수정하지 않는다.
- 태그 정의·연결·관리 UI·색상·Any/All 판정은 Lilly Framework 공통 API를 사용한다.
- Organizer는 어떤 PackageId를 어떤 카테고리/태그에 연결할지만 소유한다.
- 그룹화는 표시 방식이며 카테고리 소속 데이터를 변경하지 않는다.

## 기술 및 빌드
- Windows, .NET SDK 10 이상, RimWorld 1.7 참조 DLL(Assembly-CSharp, UnityStubs, Harmony 3.0).
- 먼저 Framework를 Release 빌드한 뒤 Organizer를 Release 빌드한다.
- CI는 빌드 성공 및 DLL 생성 여부를 검사한 다음 Assemblies/Lilly.ModOptionsOrganizer.dll만 산출 DLL로 커밋한다.
- 참조 DLL, bin, obj, PDB, 로그 및 임시 파일은 커밋하지 않는다.

## 검증 계획
| ID | 확인 항목 | 상태 |
|---|---|---|
| T-01 | Windows/.NET Release 빌드 | [~] 최종 자동 DLL 커밋 빌드 후 기록 |
| T-02 | About XML 문법 및 RimWorld 1.7 메타데이터 필드 | [x] 정적 검사 및 지원 필드 확인 |
| T-03 | 모드 옵션 메뉴 항목 위치와 기본 버튼 보존 | [ ] 게임 내 확인 필요 |
| T-04 | 카드 클릭 후 기존 모드 설정 UI 진입 | [ ] 게임 내 확인 필요 |
| T-05 | 카테고리 트리, 다중 소속, Shift 이동 | [ ] 게임 내 확인 필요 |
| T-06 | 태그 선택, OR/AND 필터, 저장/로드 | [ ] 게임 내 확인 필요 |
| T-07 | 작은 해상도와 큰 모드 목록에서 스크롤/가상화 | [ ] 게임 내 확인 필요 |
| T-08 | 게임 메뉴 즐겨찾기 패널 및 Organizer 동기화 | [ ] | 기존 즐겨찾기 기본값, 메뉴 편집, Organizer 별표/즐겨찾기 보기, 원래 설정창 실행 확인 |

## 알려진 검증 한계
- 현재까지 CI Release 컴파일은 통과했으나 RimWorld 1.7 실제 게임 프로세스에서 UI/입력 상호작용을 실행 검증하지 않았다.
- Dialog_ModSettings 선택 모드 생성자/필드는 런타임 reflection으로 탐색하므로 게임 내 동작 확인이 필요하다.
- 실제 화면 크기, 4열 카드 레이아웃 및 드래그 입력은 게임 실행 후 확인해야 한다.
