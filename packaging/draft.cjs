const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');

const recovery = 'Rerun only the failed job with the original artifacts, or delete the draft and start over.';
const digest = data => 'sha256:' + crypto.createHash('sha256').update(data).digest('hex');

function localAssets(directory) {
  const manifest = fs.readFileSync(path.join(directory, 'SHA256SUMS'));
  const rows = manifest.toString('utf8').trimEnd().split('\n').map(line => {
    const match = /^([a-f0-9]{64})  ([A-Za-z0-9._-]+)$/.exec(line);
    if (!match || ['.', '..', 'SHA256SUMS'].includes(match[2])) {
      throw new Error('Invalid entry in SHA256SUMS.');
    }
    return [match[2], 'sha256:' + match[1]];
  });
  const expected = new Map([...rows, ['SHA256SUMS', digest(manifest)]]);
  const names = fs.readdirSync(directory);
  if (expected.size !== rows.length + 1 || names.length !== expected.size ||
      names.some(name => !expected.has(name))) {
    throw new Error('Release artifacts and SHA256SUMS list different files.');
  }
  for (const name of names) {
    const stat = fs.statSync(path.join(directory, name));
    if (!stat.isFile() || stat.size === 0) throw new Error('Invalid or empty release asset ' + name + '.');
  }
  return expected;
}

function checkAssets(assets, expected, complete) {
  const present = new Set();
  for (const asset of assets) {
    if (asset.state !== 'uploaded' || !expected.has(asset.name) || present.has(asset.name) ||
        asset.digest !== expected.get(asset.name)) {
      throw new Error('Unexpected asset or digest in the draft for ' + asset.name + '. ' + recovery);
    }
    present.add(asset.name);
  }
  if (complete && present.size !== expected.size) {
    const missing = [...expected.keys()].filter(name => !present.has(name)).join(', ');
    throw new Error('The draft is missing ' + missing + '. ' + recovery);
  }
  return present;
}

async function uploadDraft(github, repo, version, directory, macosSigning) {
  const labels = new Map([
    ['notarized', 'macOS signing: Developer ID signed and Apple notarized.'],
    ['ad-hoc', 'macOS signing: Ad hoc signed. Gatekeeper can block the first launch.']
  ]);
  const label = labels.get(macosSigning);
  if (!label) throw new Error('Missing or unknown macOS signing outcome.');
  const expected = localAssets(directory);
  const api = github.rest.repos;
  const tag = 'v' + version;
  const releases = await github.paginate(api.listReleases, { ...repo, per_page: 100 });
  const matches = releases.filter(item => item.tag_name === tag);
  if (matches.some(item => !item.draft)) throw new Error('The release is already published.');
  if (matches.length > 1) throw new Error('More than one draft uses this tag. ' + recovery);
  let [release] = matches;
  if (!release) {
    ({data: release} = await api.createRelease({
      ...repo, tag_name: tag, name: 'OpenAoW ' + tag, draft: true, generate_release_notes: true,
      body: '[Download and installation notes](https://github.com/' + repo.owner + '/' +
                  repo.repo + '/blob/' + tag + '/docs/downloads.md)\n\n' + label
    }));
  }

  const target = { ...repo, release_id: release.id };
  const list = () => github.paginate(api.listReleaseAssets, { ...target, per_page: 100 });
  const assertDraft = async () => {
    const { data } = await api.getRelease(target);
    if (!data.draft) throw new Error('The release is already published.');
  };
  const existing = await list();
  const present = checkAssets(existing.filter(asset => asset.state !== 'starter'), expected, false);
  for (const asset of existing.filter(asset => asset.state === 'starter')) {
    await assertDraft();
    try {
      await api.deleteReleaseAsset({ ...repo, asset_id: asset.id });
    } catch (error) {
      throw new Error('Failed to remove interrupted upload ' + asset.name + '. ' + recovery, { cause: error });
    }
  }
  for (const [name, hash] of expected) {
    const data = fs.readFileSync(path.join(directory, name));
    if (digest(data) !== hash) throw new Error('Invalid local SHA-256 for ' + name + '. ' + recovery);
    if (present.has(name)) continue;
    await assertDraft();
    try {
      await api.uploadReleaseAsset({
        ...target, name, data,
        headers: {'content-type': 'application/octet-stream', 'content-length': data.length}
      });
    } catch (error) {
      throw new Error('Failed to upload ' + name + '. ' + recovery, { cause: error });
    }
  }
  checkAssets(await list(), expected, true);
  const { data: updated } = await api.getRelease(target);
  if (!updated.draft) throw new Error('The release is already published.');
  if (!(updated.body || '').split(/\r?\n/).includes(label)) {
    const body = (updated.body || '').split(/\r?\n/).filter(line => ![...labels.values()].includes(line)).join('\n');
    await api.updateRelease({ ...target, body: body.trimEnd() + '\n\n' + label });
  }
  return release.html_url;
}

module.exports = { uploadDraft };
