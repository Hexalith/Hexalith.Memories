import { execFile } from "node:child_process";
import { readFile, writeFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { promisify } from "node:util";

const resultPath = process.argv[2];
if (process.argv.length !== 3 || !resultPath || process.env.HEXALITH_RELEASE_CLASSIFICATION_ONLY !== "true") {
  throw new Error("Invoke the semantic-release classifier from release preflight with a result path.");
}

function getVersion(release) {
  if (release === false) {
    return null;
  }
  if (release !== null && typeof release === "object" && !Array.isArray(release)) {
    if (Object.hasOwn(release, "nextRelease")) {
      const { nextRelease } = release;
      if (nextRelease !== null && typeof nextRelease === "object" && !Array.isArray(nextRelease)
          && Object.hasOwn(nextRelease, "version") && typeof nextRelease.version === "string"
          && nextRelease.version.length !== 0) {
        return nextRelease.version;
      }
    } else if (Object.keys(release).length === 1 && Object.hasOwn(release, "releases")
        && Array.isArray(release.releases) && release.releases.length > 0) {
      // The pinned core returns only releases when it added a channel but computed no version.
      return null;
    }
  }
  throw new Error("Unexpected semantic-release result shape.");
}

// Report only fixed failure stages to the caller, never raw CLI/plugin diagnostics.
let failureExit = 21;
try {
  const checkoutRequire = createRequire(resolve("package.json"));
  const releaseModule = pathToFileURL(checkoutRequire.resolve("semantic-release"));
  const releaseManifest = new URL("package.json", releaseModule);
  const { bin } = JSON.parse(await readFile(releaseManifest, "utf8"));
  if (typeof bin?.["semantic-release"] !== "string") {
    throw new Error("The selected semantic-release installation does not declare its CLI.");
  }
  const releaseCli = fileURLToPath(new URL(bin["semantic-release"], releaseManifest));

  // The CLI checks Node and Git before dispatching even a help request.
  failureExit = 22;
  await promisify(execFile)(process.execPath, [releaseCli, "--help"]);

  // Keep the behavior of `semantic-release --dry-run --no-ci`.
  failureExit = 23;
  const { default: semanticRelease } = await import(releaseModule.href);
  const release = await semanticRelease({ dryRun: true, ci: false });
  failureExit = 24;
  const version = getVersion(release);
  failureExit = 25;
  await writeFile(resultPath, JSON.stringify({ version }), "utf8");
} catch {
  process.exitCode = failureExit;
}
