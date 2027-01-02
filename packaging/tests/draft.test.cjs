const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { test } = require('node:test');
const { uploadDraft } = require('../draft.cjs');

const hash = data => crypto.createHash('sha256').update(data).digest('hex');
const repo = { owner: 'owner', repo: 'project' };
const name = 'asset.tar.gz';
const data = 'original asset';

function fixture(assets, options = {}) {
  const directory = fs.mkdtempSync(path.join(os.tmpdir(), 'openaow-draft-'));
  fs.writeFileSync(path.join(directory, name), data);
  fs.writeFileSync(path.join(directory, 'SHA256SUMS'), hash(data) + '  ' + name + '\n');
  const release = { id: 1, draft: !options.published, tag_name: 'v1.2.3', html_url: 'draft' };
  const changes = [];
  const api = {
    listReleases: () => [release],
    listReleaseAssets: () => [...assets],
    getRelease: () => ({ data: release }),
    deleteReleaseAsset: ({ asset_id }) => {
      changes.push(['delete', asset_id]);
      assets.splice(assets.findIndex(asset => asset.id === asset_id), 1);
    },
    uploadReleaseAsset: item => {
      changes.push(['upload', item.name]);
      if (!options.dropUploads) {
        assets.push({ name: item.name, state: 'uploaded', digest: 'sha256:' + hash(item.data) });
      }
    }
  };
  const github = { rest: { repos: api }, paginate: (method, params) => method(params) };
  return { changes, upload: () => uploadDraft(github, repo, '1.2.3', directory) };
}

test('clears a starter and verifies the complete inventory on retry', async () => {
  const probe = fixture([{ name, id: 11, state: 'starter' }]);
  assert.equal(await probe.upload(), 'draft');
  assert.equal(await probe.upload(), 'draft');
  assert.deepEqual(probe.changes, [['delete', 11], ['upload', name], ['upload', 'SHA256SUMS']]);
});

test('refuses published releases, extra names and wrong digests before changing assets', async () => {
  for (const [asset, options, error] of [
    [{ name, state: 'starter' }, { published: true }, /already published/],
    [{ name: 'stale.zip', state: 'uploaded' }, {}, /stale.zip.*Rerun only the failed job/],
    [{ name, state: 'uploaded', digest: 'sha256:wrong' }, {}, /asset.tar.gz.*Rerun only the failed job/]
  ]) {
    const probe = fixture([asset], options);
    await assert.rejects(probe.upload(), error);
    assert.deepEqual(probe.changes, []);
  }
});

test('refuses to report success when the upload inventory is missing files', async () => {
  const probe = fixture([], { dropUploads: true });
  await assert.rejects(probe.upload(), /draft is missing.*asset.tar.gz.*SHA256SUMS/);
});
