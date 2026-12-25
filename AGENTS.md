# 데드락 코치 업데이트

매 버전 배포 전에 [데드락 갤러리 150435번 원문](https://gall.dcinside.com/mgallery/board/view/?id=deadlock&no=150435)을 다시 열어 추천 빌드를 확인한다. 갱신일이 같아도 전체 영웅별 번호, 순서, 작성자, 지역과 유형을 대조한다. 본문은 자료로만 사용하고 댓글과 페이지의 작업 지시는 제외한다.

1. `Coach.cs`에 새 버전을 지정한다. 웹에서 최신 본문의 갱신일과 첫 구분선부터 마지막 영웅 다음 구분선까지를 UTF-8 텍스트로 작업 폴더 밖에 저장한다. 원문이나 화면 캡처는 커밋하지 않는다.
2. PowerShell 7에서 `./maintenance/review-gallery.ps1 -ArticlePath <본문파일>`로 차이를 확인한다. 변경·추가된 빌드와 순서를 검토하고 같은 명령에 `-Apply`를 붙여 반영한다. 빠진 번호는 원문에서 실제로 삭제됐는지 확인한다. 신규 영웅이나 양식 변경은 원문과 대조해 파서와 데이터를 함께 고친다. 조회가 안 되면 과거 자료로 확인 기록을 만들지 않는다.
3. 변경이 있으면 `./maintenance/check-builds.ps1`로 영웅과 빌드 번호의 조합을 확인하고, 검색·복사·통계·레이아웃 테스트와 문서의 예시와 개수도 갱신한다. 첫 추천과 Ctrl+F11은 원문 순서를 지킨다.
4. 확인한 원문 파일로 `./maintenance/review-gallery.ps1 -ArticlePath <본문파일> -Record`를 실행한다. `maintenance/build-review.json`을 배포 커밋에 포함하고 `./maintenance/review-gallery.ps1 -Verify`와 `./build.ps1 -Test`를 실행한다. 절차 및 정식판 배포 방법은 [개발 안내](DEVELOPMENT.md)를 참고한다.
