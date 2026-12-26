// 자동 검사(ci.yml) 전용: 저장소에 적힌 로컬 배포본 경로(개발 PC 의 Neo.net/artifacts)를 검사 기계의 폴더로 바꾼다.
//
//   node .github/scripts/use-neo-packages.mjs <배포본 폴더>    (안에 nuget/ 과 npm/ 이 있어야 한다)
//
// 바꾼 파일은 커밋하지 않는다. 개발 PC 에서는 실행할 필요가 없다.

import { existsSync, readdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "../..");
const feed = resolve(process.argv[2] ?? "");
for (const name of ["nuget", "npm"]) {
  if (!process.argv[2] || !existsSync(join(feed, name))) {
    console.error(`배포본 폴더에 ${name}/ 이 없습니다: ${feed}`);
    process.exit(1);
  }
}
const slash = (path) => path.replaceAll("\\", "/");

function rewrite(file, change) {
  const path = join(root, file);
  const before = readFileSync(path, "utf8");
  const after = change(before);
  if (after === before) return;
  writeFileSync(path, after);
  console.log(`바꿈: ${file}`);
}

// 1) NuGet: neo 피드가 로컬 폴더일 때만 (https 피드면 그대로 둔다)
rewrite("nuget.config", (text) =>
  text.replace(/(<add key="neo" value=")(?!https?:)[^"]*(")/, `$1${slash(join(feed, "nuget"))}$2`),
);

// 2) npm: "file:…/neoletsgitit-<패키지>-<버전>.tgz"
const tarball = /"file:[^"]*\/(neoletsgitit-[^"/]+\.tgz)"/g;
const npmFeed = slash(join(feed, "npm"));
for (const group of ["apps", "packages"]) {
  const dir = join(root, "clients", group);
  if (!existsSync(dir)) continue;
  for (const name of readdirSync(dir)) {
    const file = `clients/${group}/${name}/package.json`;
    if (existsSync(join(root, file)))
      rewrite(file, (text) => text.replace(tarball, `"file:${npmFeed}/$1"`));
  }
}

// 3) 잠금 파일: resolved 는 clients/ 기준 상대 경로다.
//    여기서 다시 만든 tgz 는 압축 바이트가 개발 PC 것과 달라 integrity 를 뺀다 (Neo 패키지만. 소스는 커밋으로 고정돼 있다)
rewrite("clients/package-lock.json", (text) => {
  const lock = JSON.parse(text.replace(tarball, `"file:${npmFeed}/$1"`));
  for (const entry of Object.values(lock.packages)) {
    const match = /^file:.*\/(neoletsgitit-[^/]+\.tgz)$/.exec(entry.resolved ?? "");
    if (!match) continue;
    entry.resolved = `file:${slash(relative(join(root, "clients"), join(feed, "npm", match[1])))}`;
    delete entry.integrity;
  }
  return `${JSON.stringify(lock, null, 2)}\n`;
});
