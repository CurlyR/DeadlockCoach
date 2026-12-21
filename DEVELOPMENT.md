# 데드락 코치 개발 가이드

**소스와 배포 이력은 [CurlyR/DeadlockCoach](https://github.com/CurlyR/DeadlockCoach)에서 관리합니다.** 다른 PC에서 이어서 작업할 때는 최신 `main`을 받으세요. Google Drive의 문서는 백업이므로 저장소의 코드와 차이가 날 수 있습니다.

## 집에서 처음 빌드하기

Windows 11 x64에서 Git과 PowerShell 7을 사용합니다. 빌드는 Windows에 포함된 .NET Framework의 `csc.exe`와 WPF를 사용합니다. 화면 숫자를 읽으려면 Windows 언어 옵션에 광학 문자 인식(OCR) 기능이 설치돼 있어야 합니다.

쓰기 가능한 폴더에서 다음 명령을 실행하세요. 이미 복제했다면 저장소에서 `git status`로 로컬 변경을 확인하고 `git pull --ff-only`로 동기화하세요.

```powershell
git clone https://github.com/CurlyR/DeadlockCoach.git
Set-Location DeadlockCoach
./build.ps1 -Test
./build.ps1 -Destination ./DeadlockCoach.exe
./DeadlockCoach.exe --skip-update
```

`--skip-update`는 작업 중인 빌드가 정식 배포본으로 바뀌는 것을 막습니다. 새로 빌드할 때는 같은 폴더에서 실행 중인 코치를 먼저 종료하세요. 테스트는 `Try.exe`와 화면 미리보기를 만듭니다. 공개 저장소에 포함하지 않은 경기 이미지가 필요한 검사는 해당 파일이 없으면 건너뜁니다.

## 수정할 파일 찾기

| 변경하려는 기능 | 파일과 확인할 부분 |
|---|---|
| 코치 창과 단축키 | `Main.xaml`, `Coach.cs`, `Night.cs`에서 큰 창, 미니 창, 그림과 키 등록을 관리합니다. |
| 시간대별 행동과 추천 지점 | `Playbook.cs`에서 목표 시각과 조언을, `Tactics.cs`에서 지도 표시를 바꿉니다. 패치 이후에는 두 곳을 함께 확인하세요. |
| 시계 연결 | `Match.cs`와 `ClockReader.cs`에서 상단 시계를 읽습니다. 시간이 증가하는 값을 두 번 이상 확인해 연결하고, 마지막 인식 후 5초가 지나면 자동 진행을 멈춥니다. |
| 보유 영혼 | `SoulLocator.cs`가 영혼 아이콘을 찾고 `SoulReader.cs`가 큰 숫자를 읽습니다. `Wallet.cs`에서 시계와 별도로 잔액을 검증하고 구매 목표와 비교합니다. |
| 미니맵과 로밍 | `Hud.cs`에서 화면 영역을 보정합니다. `Player.cs`와 `Visitors.cs`가 내 위치와 보이는 적을 찾고 `Roam.cs`가 이동 방향과 경고를 결정합니다. |
| 테스트와 업데이트 | `Test.cs`, `build.ps1`, `Updater.cs`, `.github/workflows/release.yml`을 확인합니다. 새 소스 파일을 추가하면 빌드 목록에도 넣으세요. |

### 인식 오류를 재현할 때

- **잔액**은 1.9초 안에 두 번 읽은 값이 목표 금액을 기준으로 같은 쪽에 있고 차이가 140 영혼 또는 현재 값의 5% 중 큰 값 이내일 때 확정합니다. 마지막 확정 후 2.4초가 지나면 표시를 지웁니다. 작은 빨간 수치는 따로 더하지 않습니다.
- **라인**은 같은 구역에서 내 표시를 세 번 확인해 추정합니다. **로밍 경고**는 적이 다른 라인에서 내 쪽으로 이동하는 모습이 0.65초 이상, 최소 네 번 관측되고 거리 조건을 만족할 때 뜹니다. 내 라인에 적이 세 명 이상 두 번 연속 보일 때도 경고합니다. 시야 밖 이동, 겹친 아이콘, 단지 운반 중에는 놓칠 수 있습니다.
- **개인정보** 보호를 위해 게임이 활성 창일 때만 필요한 영역을 읽고 화면은 메모리에서 처리합니다. 업데이트를 확인할 때 GitHub에 접속합니다. 화면 캡처, 테스트 출력, 로컬 경로, 인증 정보는 공개 저장소에 올리지 마세요.

## 배포 전 확인

- [ ] `./build.ps1 -Test`가 오류 없이 끝나고 큰 창과 미니 창에서 한글이 잘리지 않습니다.
- [ ] 일반전 본인 시점에서 시계 연결 전에도 영혼을 읽습니다. 목표액을 넘기면 구매 안내가 뜨고 구매 후 잔액이 줄면 사라집니다. 직접 입력 후 자동 인식으로 복귀할 수 있습니다.
- [ ] 4분 30초에 다리 준비 안내가 나오고, 5분에 목표가 바뀝니다. Ctrl+F8로 일시 정지와 재개, Ctrl+F9로 미니 창 전환을 확인합니다.
- [ ] 자동 라인과 지도 방향을 실제 화면과 비교합니다. 다른 창으로 이동하면 실시간 지도가 사라지고 게임으로 돌아가면 다시 연결됩니다.

## 새 버전 배포하기

첫 배포 기준은 `v1.1.0`입니다. 다음 버전을 `v1.1.1`로 배포한다면 `Coach.cs`를 `[assembly: AssemblyVersion("1.1.1.0")]`으로 바꾸고 테스트하세요. 아래 예시는 `Coach.cs`만 변경한 경우입니다. 다른 변경 파일은 이름을 지정해 추가하세요.

```powershell
git status --short
git add -- Coach.cs
git diff --cached
git commit -m "Release v1.1.1"
git push origin main
git tag -a v1.1.1 -m "Deadlock Coach v1.1.1"
git push origin v1.1.1
```

태그를 푸시하면 [GitHub Actions](https://github.com/CurlyR/DeadlockCoach/actions)가 테스트와 빌드를 실행합니다. [최신 릴리스](https://github.com/CurlyR/DeadlockCoach/releases/latest)에 `DeadlockCoach.exe`가 올라왔는지 확인하세요. 오류를 고쳐 다시 배포할 때는 더 높은 버전을 사용하세요.

일반 실행 시 코치는 GitHub의 최신 정식 릴리스를 확인합니다. 새 파일 이름, 버전과 SHA-256을 검증한 뒤 교체합니다. 연결이나 검증에 실패하면 기존 버전을 계속 사용합니다. 이전 버전의 EXE를 쓰기 가능한 별도 폴더에 복사해 인수 없이 실행하고 업데이트 결과를 확인하세요.
