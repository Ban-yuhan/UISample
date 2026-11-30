# 작업지시서: 2D 스켈레톤 스트레치 타이틀 씬 (`TitleLogoScene`)

## 1. 작업 개요
- **목표**: `Assets/UI샘플/TitleLogo/`의 분리된 캐릭터/박스 파츠 8종과 가로/세로 배경 2종을 활용하여, **해상도 비율에 따라 배경 및 레이아웃이 자동 전환**되고 **Unity 2D 스켈레톤 본(Bone) 계층으로 반복 스트레칭(Squash & Stretch) 애니메이션**이 재생되는 타이틀 씬을 구현한다.
- **신규 씬 경로**: `Assets/Scenes/TitleLogoScene.unity`
- **참고 샘플**: `Assets/UI샘플/TitleLogo/Sample.gif`, `Assets/UI샘플/TitleLogo/TitleSample.png`

---

## 2. 사용 리소스 현황 (`Assets/UI샘플/TitleLogo/`)
모든 캐릭터 파츠 8종은 `2480 × 3508` 동일 캔버스 규격으로 사전 정렬되어 있다.

| 구분 | 파일명 | 해상도 | 비고 (비투명 영역 중심 / 용도) |
| :--- | :--- | :---: | :--- |
| 가로 배경 | `TitleBGHorizontal.png` | 2752 × 1536 | 가로 해상도(`width >= height`)용 |
| 세로 배경 | `TitleBGVertical.png` | 2480 × 3508 | 세로 해상도(`height > width`)용 |
| 몸통 | `Body.png` | 2480 × 3508 | 중심 (1344, 2664), 스켈레톤 코어 |
| 머리 | `Head.png` | 2480 × 3508 | 중심 (1272, 2262) |
| 귀/뒷머리 | `Ear.png` | 2480 × 3508 | 중심 (1206, 1872), Head 하위 팔로우쓰루 |
| 왼팔(화면 우측) | `leftArm.png` | 2480 × 3508 | 중심 (1518, 2316) |
| 오른팔(화면 좌측) | `rightArm.png` | 2480 × 3508 | 중심 (948, 2418) |
| 왼다리 | `leftLeg.png` | 2480 × 3508 | 중심 (1314, 2988) |
| 오른다리 | `rightLeg.png` | 2480 × 3508 | 중심 (1554, 2880) |
| 택배 상자 | `Package.png` | 2480 × 3508 | 중심 (1140, 1866), 양팔/머리 위 연동 |

---

## 3. 기능 및 아키텍처 요구사항

### 3-1. 해상도 기반 Vertical / Horizontal 레이아웃 전환 (`TitleResponsiveLayout.cs`)
- **bool 플래그 감지**: `bool _isHorizontal` 플래그로 현재 방향 상태(`Screen.width >= Screen.height`)를 명시적으로 추적·관리하고, 해상도 변경 시 플래그 변화에 따라 즉시 레이아웃을 갱신한다.
- **실시간 감지**: 시작(`Awake`/`Start`) 및 화면 크기·비율 변경 시 즉시 전환.
- **배경 스케일링**:
  - `TitleBGHorizontal` / `TitleBGVertical` 중 해당 방향 BG만 `SetActive`로 활성화.
  - 화면 비율이 달라도 여백(레터박스) 없이 화면을 꽉 채우도록 **Aspect Envelope (Cover)** 스케일 자동 계산.
- **캐릭터 배치/크기 제어 & 분할/통짜 SetActive 전환**:
  - 씬에 **분할 캐릭터(`TitleCharacterSkeleton`)**와 **통짜 캐릭터(`TitleCharacterSingle`)** 프리팹을 처음부터 올바른 하단 위치(`(0, -4.25, 0)`)에 **직접 배치**한다.
  - `TitleResponsiveLayout`은 씬에 배치된 캐릭터의 **`position`을 코드로 덮어쓰지 않고 그대로 유지**하며, 해상도 `bool _isHorizontal` 플래그 변경에 따라 **활성 캐릭터의 크기(`localScale`)만** 가로/세로 값으로 조정한다.
  - 분할/통짜 전환은 `SetActive` 및 런타임 전환 UI 버튼으로 관리한다.

### 3-2. 2D 스켈레톤 본 계층 및 반복 스트레칭 애니메이션 (분할 + 통짜)
- **분할 캐릭터 (`TitleCharacterSkeleton.prefab`)**:
  - `com.unity.2d.animation` 패키지 및 `SortingGroup` 기반 8파츠 본 계층.
  - `Bone_Root → Bone_Hip_L/R, Bone_Torso → Bone_Shoulder_L/R, Bone_Neck → Bone_Ear, Bone_Package`.
  - `TitleCharacter_StretchLoop.anim` (`WrapMode.Loop`, 1.30s)으로 부피 보존형 Squash & Stretch + Follow-through 루프.
- **통짜 캐릭터 (`TitleCharacterSingle.prefab`, `TitleCharactor.png` 사용)**:
  - `TitleCharactor.png` (`2480×3508`) 단일 이미지에 `com.unity.2d.animation`의 `SpriteSkin` + 본(Bone) + 메쉬(Geometry/Weights)를 구성하여, 통짜 이미지가 본 계층(`Bone_Root → Bone_Torso → Bone_Head/Bone_Package`)을 따라 찌그러지고 늘어나는 반복 스트레치 애니메이션(`TitleCharacterSingle_StretchLoop.anim`) 구현.

### 3-3. 프리팹 및 에디터 자동 빌드 (`TitleLogoSceneBuilder.cs`)
- **프리팹 생성**:
  - `Assets/Prefabs/TitleLogo/TitleCharacterSkeleton.prefab` (분할)
  - `Assets/Prefabs/TitleLogo/TitleCharacterSingle.prefab` (통짜)
- **에디터 메뉴**: `Tools/UI Showcase/Setup TitleLogoScene` 실행 시:
  1. `Assets/UI샘플/TitleLogo/*.png` 및 `TitleCharactor.png` 임포트 설정(Sprite, AlphaIsTransparency=true) 자동 보정.
  2. 분할/통짜 스켈레톤 프리팹 및 `AnimationClip` / `AnimatorController` 자동 생성.
  3. `TitleLogoScene.unity`에 가로/세로 BG + 분할/통짜 캐릭터 2종 배치 + `TitleResponsiveLayout`(`SetActive` 관리 + `bool` 플래그) + 모드 전환 버튼 + `BackToMainButton` 배치.
  4. `MainScene` 허브 및 Build Settings 등록 연동.

---

## 4. QA 검수 체크리스트 (Inspector 서브에이전트용)
- [ ] 컴파일 에러 0건, 경고 최소화 (`UnityEngine` / `UnityEditor` 네임스페이스 분리)
- [ ] 모든 참조(`BG`, `Bone`, `Animator`)에 대한 Null 안전성 확보
- [ ] 가로(`1920x1080`) / 세로(`1080x1920`) 해상도 전환 시 BG 교체 및 여백 없는 Aspect Envelope 정상 동작
- [ ] 캐릭터 8개 파츠의 정렬 순서(SortingOrder) 및 관절 피벗 이탈 없음 (`TitleSample.png`와 일치)
- [ ] 반복 스트레칭 애니메이션이 끊김 없는 부드러운 루프(Squash & Stretch + Follow-through)로 동작
- [ ] `TitleCharacterSkeleton.prefab` 및 `TitleLogoScene.unity` 정상 생성 및 누락된 Missing Reference 없음
