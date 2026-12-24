const crypto = require('crypto');
const { UserError, own, quoteName, isSafeName } = require('../game/text');
const { link, row, lines, page } = require('./ui');
const { NONE } = require('./forms');
const items = require('../core/items');
const { denied } = require('../core/deny');
const { DIRS } = require('../core/pose');
const tabletCmd = require('../commands/tablet');

const BUY = [1, 5, 10];
const WITHDRAW = [10, 50, 100, 500, 1000, 5000];
const RADII = [5, 10, 20, 30, 50];
const GROUPS = require('../commands/help').GROUPS || [];

function byName(a, b) {
  return a.localeCompare(b, undefined, { sensitivity: 'base' });
}

function digest(text) {
  return crypto.createHash('sha1').update(String(text)).digest('hex').slice(0, 12);
}

function atLeast(text, major, minor) {
  const m = String(text || '').match(/^BotCore (\d+)\.(\d+)/);
  return Boolean(m) && (Number(m[1]) > major || (Number(m[1]) === major && Number(m[2]) >= minor));
}

function rateCtx(env) {
  return { server: env.server, i: { member: env.member }, gameRoles: env.roles };
}

async function coins(t, env) {
  if (!env.server.botcore) return null;
  try {
    const user = await env.server.lookup(env.player);
    return await t.bot.economy.coins(env.server, user);
  } catch {
    return null;
  }
}

function result(r, title) {
  return { ok: r.ok, title: r.title || title, text: r.text, rows: [] };
}

function manage(t, env, name, label) {
  const leaf = t.forms.leaf(name, 'add');
  if (!env.pages.includes('commands') || !leaf || !t.forms.visible(env, 'commands', leaf)) return [];
  return [row(link('commands', ['c'], { c: name }), label, 'add, remove and more')];
}

async function shop(t, env, verb, q) {
  const eco = t.bot.economy;
  const doc = eco.shop(env.server);
  const held = await eco.rolesOf(rateCtx(env), env.player);
  const rate = await eco.rateOf(rateCtx(env), env.player, held);
  const off = rate.buyBy && rate.buy !== 100 ? `${rate.buyBy} price, ${rate.buy}%` : '';
  if (verb === 'i' || verb === 'b') {
    const x = own(doc.items, String(q.k || '').toLowerCase());
    if (!x || x.role) throw new UserError('That is not for sale any more.');
    if (!eco.allowed(x, held)) throw new UserError(eco.refusal(x, held, 'buy', x.name));
    const unit = eco.buyUnit(x, rate);
    const p = eco.priceFor(rate, x.hash);
    const deal = p.buyBy && p.buy !== 100 ? `${p.buyBy} price, ${p.buy}%` : '';
    if (verb === 'b') {
      const amount = Math.min(25, Math.max(1, Number.parseInt(q.a, 10) || 1));
      return result(await t.run(env, 'shop', 'shop', 'buy', { product: x.key, amount }), 'Bought');
    }
    const rows = BUY.map((n) => row(link('shop', ['b'], { k: x.key, a: n }), `Buy ${n}`, `${n * unit} coins, sent to your mailbox`, { c: 1 }));
    if (x.daily) rows.push(...lines(`At most ${x.daily} a day.`));
    if (deal) rows.push(...lines(deal));
    const job = eco.onlyText(x) ? `, for ${eco.onlyNames(x)}` : '';
    return page(x.name, rows, { status: `${unit} coins each${job}. Tap twice to buy.`, r: link('shop', ['i'], { k: x.key }) });
  }
  const goods = Object.values(doc.items).filter((x) => !x.role);
  const all = goods.filter((x) => eco.allowed(x, held)).sort((a, b) => byName(a.category || '', b.category || '') || byName(a.name, b.name));
  const rows = manage(t, env, 'shop', 'Edit the shop').concat(all.map((x) => row(link('shop', ['i'], { k: x.key }), x.name, `${eco.buyUnit(x, rate)} coins${x.daily ? `, ${x.daily} a day` : ''}${eco.onlyText(x) ? `, ${eco.onlyNames(x)}` : ''}`)));
  const have = all.length ? await coins(t, env) : null;
  const unlinked = !held.linked && goods.some((x) => !eco.allowed(x, held) && eco.onlyOf(x).some((r) => r.k.startsWith('d:')));
  const empty = goods.length ? 'Nothing here for your roles yet.' : 'Nothing for sale yet.';
  const status = unlinked ? 'Link Discord in Me to see your job items.' : !all.length ? empty : have != null ? `You have ${have} coins${off ? `, ${off}` : ''}` : off;
  return page('Shop', rows, { status, r: 'shop' });
}

async function sell(t, env, verb, q) {
  const eco = t.bot.economy;
  if (verb === 'q' || verb === 'd') {
    const key = String(q.k || '');
    let shown = null;
    const r = await t.run(env, 'sell', 'sell', 'item', { goods: key }, {
      confirmer: async (title, text) => {
        if (verb === 'd' && digest(text) === q.h) return true;
        shown = { title, text };
        return false;
      },
    });
    if (shown) {
      return {
        ok: true,
        title: verb === 'd' ? 'The offer changed' : shown.title,
        rows: [row(link('sell', ['d'], { k: key, h: digest(shown.text) }), 'Sell', 'the items are gone once you tap', { m: 's' })],
        text: shown.text,
      };
    }
    return result(r, 'Sold');
  }
  const doc = eco.buyback(env.server);
  const held = await eco.rolesOf(rateCtx(env), env.player);
  const rate = await eco.rateOf(rateCtx(env), env.player, held);
  const every = Object.entries(doc.items);
  const entries = every.filter(([, x]) => eco.allowed(x, held)).sort(([, a], [, b]) => byName(a.name, b.name));
  const groups = new Map();
  const opens = (x) => !own(doc.items, String(x.hash)) || !eco.allowed(own(doc.items, String(x.hash)), held);
  for (const [, x] of entries) if (x.material && opens(x) && !groups.has(x.hash)) groups.set(x.hash, x.base || x.name);
  const all = entries.length ? [row(link('sell', ['q'], { k: 'everything' }), 'Everything I carry', 'all the bot buys, bags stay')] : [];
  const rows = all.concat([...groups].map(([hash, base]) => row(link('sell', ['q'], { k: `all:${hash}` }), base, 'any kind, priced by what you carry')))
    .concat(entries.map(([k, x]) => row(link('sell', ['q'], { k }), x.name, `${eco.sellUnit(env.server, x, rate)} coins each${x.daily ? `, ${x.daily} a day` : ''}${eco.onlyText(x) ? `, ${eco.onlyNames(x)}` : ''}`)));
  const bonus = rate.sellBy && rate.sell !== 100 ? ` ${rate.sellBy} price, ${rate.sell}%.` : '';
  const unlinked = !held.linked && every.some(([, x]) => !eco.allowed(x, held) && eco.onlyOf(x).some((r) => r.k.startsWith('d:')));
  const none = every.length ? 'Nothing here for your roles yet.' : 'The bot buys nothing yet.';
  const status = doc.paused ? 'Buying is paused right now.' : unlinked ? 'Link Discord in Me to see your job items.' : rows.length ? `Tap one to see the offer.${bonus}` : none;
  return page('Sell', manage(t, env, 'sell', 'Edit the sell list').concat(rows), { status, r: 'sell' });
}

async function me(t, env, verb, q) {
  if (verb === 'cash') {
    const have = await coins(t, env);
    if (have == null) throw new UserError('Coins need BotCore on the server.');
    const amount = Number.parseInt(q.a, 10);
    if (Number.isInteger(amount)) return result(await t.run(env, 'me', 'withdraw', null, { amount }), 'Withdrawn');
    const rows = WITHDRAW.filter((n) => n < have).map((n) => row(link('me', ['cash'], { a: n }), `${n} coins`, 'a coin pouch in your mailbox', { c: 1 }));
    if (have > 0) rows.push(row(link('me', ['cash'], { a: have }), `All ${have} coins`, 'a coin pouch in your mailbox', { c: 1 }));
    return page('Withdraw', rows.length ? rows : lines('You have no coins.'), { status: `You have ${have} coins`, r: 'me/cash' });
  }
  if (verb === 'l') {
    const code = t.bot.links.fromGame(env.server, env.player);
    return { ok: true, title: 'Link Discord', rows: [], text: `Your code is ${code}. In Discord, type /link confirm ${code} within 5 minutes.` };
  }
  if (verb === 's') return result(await t.run(env, 'me', 'stats', 'player', { player: env.player }), 'Your stats');
  if (verb === 'where') {
    const p = await env.server.position(env.player).catch(() => null);
    const plot = p && p.chunk ? t.bot.plots.at(env.server, p.chunk) : null;
    return { ok: true, title: 'Where am I', rows: [], text: p && p.chunk ? `Chunk ${p.chunk}. ${plot ? `This is the plot ${plot.name} of ${plot.owner}.` : 'No plot here.'}` : 'Could not read where you are.' };
  }
  const have = await coins(t, env);
  const rows = [];
  if (have != null) rows.push(row('me/cash', 'Withdraw coins', 'get a coin pouch in your mailbox'));
  if (env.discordId) rows.push(...lines('Your account is linked to Discord.'));
  else rows.push(row('me/l', 'Link Discord', 'get a code for /link confirm'));
  rows.push(row('me/s', 'My stats', 'playtime and more'));
  rows.push(row('me/where', 'Where am I', 'chunk and plot'));
  return page('Me', rows, { status: have != null ? `You have ${have} coins` : '', r: 'me' });
}

function isMine(env, p) {
  return p.owner.toLowerCase() === env.player.toLowerCase();
}

function may(t, env, p, right) {
  return env.staff || (isMine(env, p) && t.bot.plots.ownerMay(env.server, right));
}

function needMay(t, env, p, right, what) {
  if (may(t, env, p, right)) return;
  const r = t.bot.plots.constructor.right(right);
  if (isMine(env, p)) throw new UserError(`An admin turned off ${r ? r.short : right} for plot owners on this server.`);
  throw new UserError(`Only ${p.owner} or staff can ${what}.`);
}

function mayEdit(t, env, p) {
  return may(t, env, p, 'arrival') || may(t, env, p, 'size') || (may(t, env, p, 'name') && t.canType(env));
}

function editText(t, env, p) {
  const parts = [];
  if (may(t, env, p, 'size')) parts.push('grow, shrink');
  if (env.staff) parts.push('mode');
  if (may(t, env, p, 'arrival')) parts.push('arrival');
  if (may(t, env, p, 'name') && t.canType(env)) parts.push('rename');
  return parts.join(', ');
}

function canItems(env) {
  return env.level === 'owner' || (Boolean(env.discordId) && env.level === 'admin');
}

function spotOf(text) {
  const m = String(text || '').match(/^(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)@(-?\d+)$/);
  if (!m) return null;
  const pos = [Number(m[1]), Number(m[2]), Number(m[3])];
  if (pos.some((v) => !Number.isFinite(v) || Math.abs(v) > 5000)) return null;
  return { pos, yaw: ((Number(m[4]) % 360) + 360) % 360 };
}

function chunkAt(pos) {
  return `${Math.floor((pos[0] + 2048) / 64)}-${Math.floor((pos[2] + 2048) / 64)}`;
}

async function plots(t, env, verb, q) {
  const pl = t.bot.plots;
  const s = env.server;
  const name = String(q.p || '').toLowerCase();
  const get = () => {
    const p = own(pl.doc(s), name);
    if (!p) throw new UserError(`There is no plot called "${q.p}".`);
    return p;
  };
  const staffOnly = () => {
    if (!env.staff) throw new UserError('Only staff can do that.');
  };
  const go = (sub, values) => t.run(env, 'plots', 'plot', sub, values);
  switch (verb) {
    case 'l': {
      staffOnly();
      const list = Object.values(pl.doc(s)).sort((a, b) => byName(a.name, b.name));
      const to = q.d ? 'dd' : q.e ? 'e' : 'v';
      const rows = list.map((p) => row(link('plots', [to], { p: p.name }), p.name, `${p.owner}, ${p.chunks.length} chunk${p.chunks.length === 1 ? '' : 's'}`, to === 'dd' ? { c: 1, w: 1 } : {}));
      return page(q.d ? 'Delete which plot?' : q.e ? 'Edit which plot?' : 'Plots', rows, { status: list.length ? (q.d ? 'Tap twice to delete.' : '') : 'No plots yet.', r: link('plots', ['l'], { e: q.e, d: q.d }) });
    }
    case 'c': {
      staffOnly();
      const chunk = await t.chunkOf(env, env.player);
      if (!chunk) throw new UserError('Could not read the chunk you stand in.');
      const clash = pl.at(s, chunk);
      if (clash) return { ok: false, title: 'Taken', text: `Chunk ${chunk} already belongs to ${clash.name}.` };
      const owners = [env.player, ...t.online(env).filter((n) => n.toLowerCase() !== env.player.toLowerCase())];
      const rows = owners.map((o) => row(link('plots', ['cc'], { o }), o === env.player ? `Me (${o})` : o, `owns a new plot at ${chunk}`, { c: 1 }));
      return page('Who owns it?', rows, { status: `New plot on chunk ${chunk}, where you stand`, r: 'plots/c' });
    }
    case 'cc': {
      staffOnly();
      const owner = String(q.o || '');
      if (!isSafeName(owner)) throw new UserError('Pick an owner.');
      const chunk = await t.chunkOf(env, env.player);
      if (!chunk) throw new UserError('Could not read the chunk you stand in.');
      const taken = pl.doc(s);
      let plotName = null;
      for (let i = 1; !plotName && i < 50; i += 1) {
        const n = (i === 1 ? owner : `${owner} ${i}`).toLowerCase().replace(/[^a-z0-9 _-]/g, '').trim() || `plot ${i}`;
        if (!taken[n]) plotName = n;
      }
      const made = await go('claim', { name: plotName, owner, chunks: chunk });
      if (!made.ok) return result(made, 'Plot');
      await go('spawn', { plot: plotName, player: env.player }).catch(() => null);
      return { ok: true, title: 'Plot created', rows: [], text: `${plotName} for ${owner} on chunk ${chunk}. Its arrival spot is where you stand. Grow it from Edit.` };
    }
    case 'here': {
      const chunk = await t.chunkOf(env, env.player);
      const p = chunk ? pl.at(s, chunk) : null;
      if (!p) return { ok: true, title: 'No plot here', rows: [], text: chunk ? `Chunk ${chunk} has no plot.` : 'Could not read where you are.' };
      return plots(t, env, 'v', { p: p.name });
    }
    case 'v': {
      const p = get();
      if (!env.staff && !pl.allowed(s, p, env.player)) throw new UserError('That is not your plot.');
      const rows = [];
      if (env.staff) rows.push(row(link('plots', ['go'], { p: p.name }), 'Go there', 'teleport to its arrival spot'));
      if (may(t, env, p, 'members')) {
        rows.push(row(link('plots', ['t'], { p: p.name }), 'Trust a player', 'they can enter'));
        if (p.trusted.length) rows.push(row(link('plots', ['u'], { p: p.name }), 'Untrust a player', `${p.trusted.length} trusted`));
      }
      rows.push(row(link('plots', ['pref'], { p: p.name }), 'Main plot', 'the plot tree sends you here'));
      if (mayEdit(t, env, p)) rows.push(row(link('plots', ['e'], { p: p.name }), 'Edit', editText(t, env, p)));
      if (env.staff) rows.push(row(link('plots', ['dd'], { p: p.name }), 'Delete', 'the plot is gone', { c: 1, w: 1 }));
      rows.push(...lines(`Owner ${p.owner}. Chunks ${p.chunks.join(', ')}. Mode ${p.mode}.${p.trusted.length ? ` Trusted: ${p.trusted.join(', ')}.` : ''}`));
      return page(p.name, rows, { r: link('plots', ['v'], { p: p.name }) });
    }
    case 'b': {
      const p = get();
      const mine = p.owner.toLowerCase() === env.player.toLowerCase();
      const trusted = pl.allowed(s, p, env.player);
      const manage = env.staff || mine;
      const set = pl.settings(s);
      const rows = [];
      if (may(t, env, p, 'members')) {
        rows.push(row(link('plots', ['t'], { p: p.name }), 'Trust a player', 'they can enter and take things'));
        if (p.trusted.length) rows.push(row(link('plots', ['u'], { p: p.name }), 'Untrust a player', `${p.trusted.length} trusted`));
      }
      if (may(t, env, p, 'sign')) rows.push(row(`${link('plots', ['bh'], { p: p.name })}&h={here}`, 'Put this sign here', 'it stands where you stand', { c: 1 }));
      if (may(t, env, p, 'arrival')) rows.push(row(link('plots', ['sp'], { p: p.name }), 'Arrival spot here', 'where Go there and the plot tree land', { c: 1 }));
      if (may(t, env, p, 'mode') && (env.staff || p.mode !== 'off')) rows.push(row(link('plots', ['pm'], { p: p.name }), p.mode === 'eject' ? 'Mode: private' : p.mode === 'warn' ? 'Mode: open, with a warning' : 'Mode: off', p.mode === 'eject' ? 'tap to let visitors in' : 'tap to keep strangers out', { m: 's' }));
      if (!env.staff && mine && (may(t, env, p, 'size') || (may(t, env, p, 'name') && t.canType(env)))) rows.push(row(link('plots', ['e'], { p: p.name }), 'Edit', editText(t, env, p).replace(', arrival', '').replace(/^arrival, /, '')));
      if (trusted) rows.push(row(link('plots', ['pref'], { p: p.name }), 'Main plot', 'the plot tree sends you here'));
      if (canItems(env)) rows.push(row(link('plots', ['it'], { p: p.name }), p.items === false ? 'Items: anyone may take' : 'Items: guarded', p.items === false ? 'tap to put back what strangers take' : 'tap to let anyone take things here', { m: 's' }));
      if (env.staff) {
        rows.push(row(link('plots', ['go'], { p: p.name }), 'Go there', 'teleport to its arrival spot'));
        rows.push(row(link('plots', ['ex'], { p: p.name }), `Exit: ${p.exit ? pl.exitText(p.exit) : `${pl.exitText(set.exit)} (default)`}`, 'where intruders and leavers go'));
        rows.push(row(link('plots', ['e'], { p: p.name }), 'Edit', 'grow, shrink, mode'));
        rows.push(row('plots/gs', 'Rules for every plot', `leave ${set.leave ? 'on' : 'off'}, items ${set.items ? 'on' : 'off'}`));
        rows.push(row(link('plots', ['dd'], { p: p.name }), 'Delete', 'the plot is gone', { c: 1, w: 1 }));
      }
      const who = p.trusted.length ? ` Trusted: ${p.trusted.join(', ')}.` : '';
      rows.push(...lines(`Owner ${p.owner}. ${p.mode === 'eject' ? 'Private: strangers are sent to the exit.' : p.mode === 'warn' ? 'Open: visitors are warned.' : 'Open.'}${manage ? who : ''}`));
      return page(`Plot ${p.name}`, rows, { status: mine ? 'Your plot' : trusted ? `Trusted by ${p.owner}` : env.staff ? 'Staff view' : 'Visitor', r: link('plots', ['b'], { p: p.name }) });
    }
    case 'bh': {
      const p = get();
      needMay(t, env, p, 'sign', 'move this sign');
      const spot = spotOf(q.h);
      if (!spot) throw new UserError('The game did not say where you stand. Update BotCore.Client to 1.12.');
      if (!env.staff && !p.chunks.includes(chunkAt(spot.pos))) throw new UserError('Stand inside your plot to put its sign there.');
      p.board = spot;
      pl.save(s);
      return { ok: true, title: 'Sign moved', rows: [], text: `The sign for ${p.name} now stands where you stand, facing the way you look.` };
    }
    case 'pm': {
      const p = get();
      needMay(t, env, p, 'mode', 'change this plot');
      if (p.mode === 'off' && !env.staff) throw new UserError('Staff turned this plot off. Ask an admin.');
      p.mode = p.mode === 'eject' ? 'warn' : 'eject';
      pl.save(s);
      return plots(t, env, 'b', { p: p.name });
    }
    case 'it': {
      const p = get();
      if (!canItems(env)) throw new UserError('Only a server Owner or a linked Discord admin can change this.');
      return result(await go('items', { plot: p.name, on: p.items === false }), 'Plot items');
    }
    case 'ex': {
      staffOnly();
      const p = get();
      if (q.a) return result(await go('exit', { plot: p.name, area: String(q.a) }), 'Exit');
      const rows = [
        row(link('plots', ['ex'], { p: p.name, a: 'default' }), 'Server default', pl.exitText(pl.settings(s).exit), { m: 'u' }),
        row(link('plots', ['ex'], { p: p.name, a: 'TownHall' }), 'Town Hall', 'the plaza by the Town Hall', { m: 'u' }),
        row(link('plots', ['ex'], { p: p.name, a: 'RespawnPoint' }), 'Respawn point', 'where new players start', { m: 'u' }),
      ];
      return page('Exit for this plot', rows, { status: `Now: ${pl.exitText(pl.exitOf(s, p))}`, r: link('plots', ['ex'], { p: p.name }) });
    }
    case 'gs': {
      staffOnly();
      const set = pl.settings(s);
      const rows = [
        row('plots/gl', `Leaving: ${set.leave ? 'sent to the exit' : 'walk out freely'}`, 'owners and trusted who walk out', { m: 's' }),
        row('plots/gx', `Default exit: ${pl.exitText(set.exit)}`, 'tap to switch Town Hall or respawn', { m: 's' }),
      ];
      if (canItems(env)) rows.push(row('plots/gi', `Items: ${set.items ? 'guarded' : 'off'}`, `bypass roles: ${set.bypass.join(', ') || 'none'}`, { m: 's' }));
      const on = pl.constructor.RIGHTS.filter((r) => set.rights[r.key]).length;
      rows.push(row('plots/gr', 'What plot owners may change', `${on} of ${pl.constructor.RIGHTS.length} switches on`));
      return page('Rules for every plot', rows, { r: 'plots/gs' });
    }
    case 'gr': {
      staffOnly();
      const set = pl.settings(s);
      if (q.k) {
        const r = pl.constructor.right(String(q.k));
        if (!r) throw new UserError('That is not a plot owner switch.');
        const done = await t.run(env, 'plots', 'plotrights', 'set', { what: r.key, on: !set.rights[r.key] });
        if (!done.ok) return result(done, 'Plot owners');
      }
      const rows = pl.constructor.RIGHTS.map((r) => row(link('plots', ['gr'], { k: r.key }), `${r.label}: ${set.rights[r.key] ? 'yes' : 'no'}`, set.rights[r.key] ? 'owners may, tap to stop it' : 'only staff, tap to let owners', { m: 's' }));
      return page('What plot owners may change', rows, { status: 'Admins and staff can always change everything.', r: 'plots/gr' });
    }
    case 'gl':
      staffOnly();
      await go('leave', { on: !pl.settings(s).leave });
      return plots(t, env, 'gs', {});
    case 'gx': {
      staffOnly();
      const cur = pl.settings(s).exit;
      await go('exit', { area: cur && cur.point ? 'RespawnPoint' : 'TownHall' });
      return plots(t, env, 'gs', {});
    }
    case 'gi':
      if (!canItems(env)) throw new UserError('Only a server Owner or a linked Discord admin can change this.');
      await go('items', { on: !pl.settings(s).items });
      return plots(t, env, 'gs', {});
    case 'go':
      staffOnly();
      return result(await go('teleport', { plot: get().name, player: env.player }), 'Teleported');
    case 'pref':
      return result(await go('prefer', { plot: get().name }), 'Main plot');
    case 't':
    case 'u': {
      const p = get();
      needMay(t, env, p, 'members', `change who is trusted on ${p.name}`);
      if (q.n) return result(await go(verb === 't' ? 'trust' : 'untrust', { plot: p.name, name: String(q.n) }), 'Done');
      const names = verb === 't'
        ? t.online(env).filter((n) => n.toLowerCase() !== p.owner.toLowerCase() && !p.trusted.some((x) => x.toLowerCase() === n.toLowerCase()))
        : p.trusted;
      const rows = names.map((n) => row(link('plots', [verb], { p: p.name, n }), n, verb === 't' ? 'can enter' : 'can no longer enter', { m: 'u' }));
      return page(verb === 't' ? 'Trust who?' : 'Untrust who?', rows.length ? rows : lines(verb === 't' ? 'Nobody else is online.' : 'Nobody is trusted.'), { r: link('plots', [verb], { p: p.name }) });
    }
    case 'e': {
      const p = get();
      if (!mayEdit(t, env, p)) needMay(t, env, p, 'size', 'edit this plot');
      const rows = [];
      if (may(t, env, p, 'size')) {
        rows.push(row(link('plots', ['g'], { p: p.name }), 'Grow here', env.staff ? 'add the chunk you stand in' : 'add the chunk you stand in, next to the plot', { c: 1 }));
        rows.push(row(link('plots', ['s'], { p: p.name }), 'Shrink here', 'remove the chunk you stand in', { c: 1 }));
      }
      if (env.staff) rows.push(row(link('plots', ['m'], { p: p.name }), `Mode: ${p.mode}`, 'what happens to intruders'));
      if (may(t, env, p, 'arrival')) rows.push(row(link('plots', ['sp'], { p: p.name }), 'Arrival spot here', 'where Go there and the tree land', { c: 1 }));
      if (may(t, env, p, 'name') && t.canType(env)) rows.push(row(`${link('plots', ['rn'], { p: p.name })}&to=`, `name: ${p.name}`, 'New name (up to 32)', { m: 'k' }));
      return page(`Edit ${p.name}`, rows, { status: `Chunks ${p.chunks.join(', ')}`, r: link('plots', ['e'], { p: p.name }) });
    }
    case 'rn': {
      const p = get();
      needMay(t, env, p, 'name', 'rename this plot');
      const to = String(q.to || '').trim();
      if (!to) throw new UserError('Type a new name.');
      return result(await t.run(env, 'plots', 'plotrename', null, { plot: p.name, name: to.slice(0, 32) }), 'Plot renamed');
    }
    case 'g': {
      const p = get();
      needMay(t, env, p, 'size', 'grow this plot');
      return result(await go('grow', { plot: p.name, player: env.player }), 'Grown');
    }
    case 's': {
      needMay(t, env, get(), 'size', 'shrink this plot');
      const chunk = await t.chunkOf(env, env.player);
      if (!chunk) throw new UserError('Could not read the chunk you stand in.');
      return result(await go('shrink', { plot: get().name, chunk }), 'Shrunk');
    }
    case 'sp': {
      const p = get();
      needMay(t, env, p, 'arrival', 'move the arrival spot');
      return result(await go('spawn', { plot: p.name, player: env.player }), 'Arrival spot');
    }
    case 'm': {
      staffOnly();
      const p = get();
      const leaf = t.forms.leaf('plot', 'mode');
      const opt = leaf && leaf.options.find((o) => o.name === 'mode');
      if (q.v) return result(await go('mode', { plot: p.name, mode: String(q.v) }), 'Mode');
      const rows = (opt ? opt.choices : []).map((c) => row(link('plots', ['m'], { p: p.name, v: c.value }), c.name, '', { m: 'u' }));
      return page('Mode', rows, { status: `Now: ${p.mode}`, r: link('plots', ['m'], { p: p.name }) });
    }
    case 'dd':
      staffOnly();
      return result(await go('delete', { plot: get().name }), 'Deleted');
    default: {
      if (env.staff) {
        return page('Plots', [
          row('plots/l', 'Plot list', 'every plot'),
          row('plots/c', 'Create a plot here', 'on the chunk you stand in'),
          row(link('plots', ['l'], { e: 1 }), 'Edit a plot', 'grow, shrink, trust, mode'),
          row(link('plots', ['l'], { d: 1 }), 'Delete a plot', 'pick one, tap twice'),
          row('plots/here', 'Plot where I stand', 'which plot this chunk is'),
          row('plots/gs', 'Rules for every plot', 'leaving, exit, items, what owners may change'),
        ], { r: 'plots' });
      }
      const mine = Object.values(pl.doc(s)).filter((p) => pl.allowed(s, p, env.player)).sort((a, b) => byName(a.name, b.name));
      const rows = mine.map((p) => row(link('plots', ['v'], { p: p.name }), p.name, p.owner.toLowerCase() === env.player.toLowerCase() ? 'yours' : `trusted by ${p.owner}`));
      rows.push(row('plots/here', 'Plot where I stand', 'which plot this chunk is'));
      return page('Plots', rows, { status: mine.length ? '' : 'You have no plot yet. Ask an admin.', r: 'plots' });
    }
  }
}

async function actions(t, env, verb, q) {
  const list = t.actionsFor(env);
  const a = q.k ? list.find((x) => x.key === String(q.k).toLowerCase()) : null;
  if (verb === 'a' || verb === 'r') {
    if (!a) throw new UserError('That action is not yours to use.');
    if (a.target === 'player' && !q.p) {
      const rows = t.online(env).map((n) => row(link('actions', ['r'], { k: a.key, p: n }), n === env.player ? `Me (${n})` : n, '', { c: 1 }));
      return page(`${a.label}: who?`, rows, { r: link('actions', ['a'], { k: a.key }) });
    }
    if (verb === 'a') return page(a.label, [row(link('actions', ['r'], { k: a.key }), `Run ${a.label}`, a.cooldown ? `then wait ${a.cooldown} min` : '', { c: 1 })], { r: link('actions', ['a'], { k: a.key }) });
    return runAction(t, env, a, a.target === 'player' ? String(q.p) : env.player);
  }
  const rows = list.sort((x, y) => byName(x.label, y.label)).map((x) => row(link('actions', ['a'], { k: x.key }), x.label, x.target === 'player' ? 'on a player you pick' : 'on you'));
  return page('Actions', rows.length ? rows : lines('No actions for your role.'), { r: 'actions' });
}

async function runAction(t, env, a, target) {
  const s = env.server;
  if (!s.online) throw new UserError('The server is not connected.');
  const who = s.find(target);
  if (!who || !isSafeName(who.username)) throw new UserError(`${target} is not online.`);
  const key = `${s.id}:${a.key}:${env.player.toLowerCase()}`;
  const last = t.used.get(key) || 0;
  const wait = a.cooldown * 60000 - (Date.now() - last);
  if (wait > 0) throw new UserError(`Wait ${Math.ceil(wait / 60000)} more minute${Math.ceil(wait / 60000) === 1 ? '' : 's'}.`);
  const kit = own(t.bot.store.get(`server-${s.id}-cc`, {}), a.key);
  if (!kit) throw new UserError('That action is gone.');
  t.used.set(key, Date.now());
  let ok = 0;
  for (const template of kit) {
    const text = template.replace(/"?\{player\}"?/g, () => quoteName(who.username));
    const r = await s.run(text, { allowError: true, timeout: 60000 });
    if (!r.error) ok += 1;
  }
  t.note(env, `action ${a.key}`, `on ${who.username}`, ok === kit.length ? 'ok' : 'error', `${ok} of ${kit.length} steps worked`);
  return { ok: ok > 0, title: a.label, rows: [], text: ok === kit.length ? `Done${who.username === env.player ? '' : ` on ${who.username}`}.` : `${ok} of ${kit.length} steps worked.` };
}

function client18(env) {
  const m = String(env.client || '').match(/^(\d+)\.(\d+)/);
  return Boolean(m) && (Number(m[1]) > 1 || (Number(m[1]) === 1 && Number(m[2]) >= 8));
}

function client19(env) {
  const m = String(env.client || '').match(/^(\d+)\.(\d+)/);
  return Boolean(m) && (Number(m[1]) > 1 || (Number(m[1]) === 1 && Number(m[2]) >= 9));
}

function roomRows(env) {
  if (!client18(env)) return [row('room', 'Control room', 'every page on big boards around you', { m: 'o' })];
  return [
    row('sky', 'Control room', 'a staff room above the map', { m: 'o' }),
    row('room', 'Boards here', 'the six boards where you stand', { m: 'o' }),
  ];
}

async function sky(t, env, go) {
  const s = env.server;
  if (!env.staff) throw new UserError('The control room is for staff.');
  if (!client18(env)) throw new UserError('The control room needs BotCore.Client 1.8 or newer.');
  if (env.room === false && go !== 'leave') throw new UserError('The room line in this server\'s tablet.txt does not let you into the control room.');
  if (!s.online) throw new UserError('The server is not connected.');
  if (!atLeast(s.botcore, 1, 7)) throw new UserError('The control room needs BotCore.Server 1.7 or newer on this server.');
  const room = t.bot.sky;
  const where = (v) => v.map((n) => n.toFixed(2)).join(',');
  if (go === 'plan') {
    const p = room.plan(s, env.player);
    return { ok: true, title: 'Control room', rows: [], text: 'Building the floor.', spot: where(p.spot), seat: where(p.seat) };
  }
  if (go === 'enter') {
    const r = await room.enter(s, env.player);
    t.note(env, 'room enter', env.player, 'ok', `seat ${r.k} at ${where(r.seat)} from ${where(r.entry)}`);
    return { ok: true, title: 'Control room', rows: [], text: r.again ? 'Back to your seat.' : 'Up you go. Tap Leave on a board to go back.', spot: where(room.spot(s)), seat: where(r.seat) };
  }
  if (go === 'leave') {
    const r = await room.leave(s, env.player);
    t.note(env, 'room leave', env.player, 'ok', `back to ${where(r.entry)}`);
    return { ok: true, title: 'Control room', rows: [], text: 'Back where you were.' };
  }
  throw new UserError('Unknown control room step.');
}

async function players(t, env, verb, q) {
  const s = env.server;
  if (verb === 'v' || verb === 'b' || verb === 'f' || verb === 'ping') {
    const who = String(q.p || '');
    const p = s.find(who);
    if (!p) throw new UserError(`${who} is not online.`);
    const n = p.username;
    if (verb === 'f') return freeze(t, env, n, q.on === '1');
    if (verb === 'ping') return ping(t, env, n, q.on !== '0');
    if (verb === 'b') {
      const reason = `Banned in game by ${env.player}`;
      const rows = [[24, '1 day'], [168, '1 week'], [0, 'Forever']].map(([h, label]) => row(link('players', ['x', 'ban', 'add'], { player: n, hours: h || null, reason }), label, '', { c: 1, w: h === 0 ? 1 : 0 }));
      return page(`Ban ${n}`, rows, { status: 'Tap twice. The bot keeps the ban.', r: link('players', ['b'], { p: n }) });
    }
    const x = (cmd, sub, values, label, d, extra) => row(link('players', ['x', cmd, sub || NONE], values), label, d, extra);
    const rows = [
      x('tp', 'summon', { player: n }, 'Bring', 'to you'),
      x('tp', 'goto', { target: n }, 'TP to', 'go to them'),
      x('heal', null, { player: n }, 'Heal', 'to full'),
      row(link('players', ['f'], { p: n, on: 1 }), 'Freeze', 'they cannot walk', { c: 1 }),
      row(link('players', ['f'], { p: n, on: 0 }), 'Unfreeze', 'walking speed back'),
      x('kick', null, { player: n }, 'Kick', 'they can come back', { c: 1 }),
      row(link('players', ['b'], { p: n }), 'Ban', '1 day, 1 week or forever'),
      x('kill', null, { player: n }, 'Kill', '', { c: 1, w: 1 }),
      x('godmode', null, { player: n, on: 'true' }, 'God mode on', ''),
      x('godmode', null, { player: n, on: 'false' }, 'God mode off', ''),
      x('player', 'inventory', { player: n }, 'Inventory', 'what they carry'),
      x('player', 'info', { player: n }, 'Info', 'where, health, plot'),
    ].filter((r) => n.toLowerCase() !== env.player.toLowerCase() || !/^(Bring|TP to|Kick|Ban)$/.test(r.t));
    if (canPing(env, n)) rows.splice(2, 0, row(link('players', ['ping'], { p: n }), 'Ping', 'a beam over them that only you see'));
    if (env.pages.includes('spawn')) rows.push(row(link('spawn', ['w', 'spawn', NONE], { player: n, amount: 1 }), 'Spawn for them', 'pick an item'));
    if (n.toLowerCase() !== env.player.toLowerCase() && atLeast(s.botcore, 1, 7) && t.may(env, 'players', 'tablet', 'block')) {
      const off = ((await tabletCmd.blockedList(s).catch(() => null)) || []).includes(n.toLowerCase());
      rows.push(row(link('players', ['k'], { p: n, on: off ? 0 : 1 }), off ? 'Unblock tablet' : 'Block tablet', off ? 'give them the bot tablet back' : 'no bot tablet for them', off ? {} : { c: 1, w: 1 }));
    }
    if (env.pages.includes('commands')) rows.push(row(link('commands', ['on'], { p: n }), 'More commands', `every command for ${n}`));
    return page(n, rows, { r: link('players', ['v'], { p: n }) });
  }
  if (verb === 'k') {
    const who = String(q.p || '');
    if (!isSafeName(who) || who.toLowerCase() === env.player.toLowerCase()) throw new UserError('Pick someone else.');
    const on = q.on === '1';
    return t.run(env, 'players', 'tablet', on ? 'block' : 'unblock', { player: who });
  }
  if (verb === 'map') return playerMap(t, env);
  if (verb === 'sky') return sky(t, env, String(q.go || ''));
  if (s.online && Date.now() - (s.rosterAt || 0) > 15000) await s.refreshRoster().catch(() => {});
  const list = t.online(env);
  const rows = list.map((n) => row(link('players', ['v'], { p: n }), n === env.player ? `Me (${n})` : n, ''));
  if (env.staff && !t.menuBlock(env)) rows.unshift(...roomRows(env));
  return page('Players', rows, { status: list.length ? `${list.length} online` : 'Nobody is online.', r: 'players' });
}

function canPing(env, n) {
  return ['admin', 'owner'].includes(env.level) && n.toLowerCase() !== env.player.toLowerCase() && atLeast(env.server.botcore, 1, 11) && clientAt(env, 1, 13);
}

async function ping(t, env, n, on) {
  if (!['admin', 'owner'].includes(env.level)) throw new UserError('Ping is for admins.');
  if (n.toLowerCase() === env.player.toLowerCase()) throw new UserError('Pick someone else.');
  if (!atLeast(env.server.botcore, 1, 11)) throw new UserError('Ping needs BotCore.Server 1.11 or newer on this server.');
  if (!clientAt(env, 1, 13)) throw new UserError('Ping needs BotCore.Client 1.13 or newer.');
  await env.server.show(`ping ${quoteName(env.player)} ${quoteName(n)} ${on ? 30 : 0}`);
  t.note(env, on ? 'ping' : 'ping off', n, 'ok');
  if (!on) return { ok: true, title: 'Ping off', rows: [], text: `The beam over ${n} is gone.` };
  return { ok: true, title: `Ping ${n}`, rows: [row(link('players', ['ping'], { p: n, on: 0 }), 'Ping off', 'take the beam away now')], status: `A beam over ${n} for 30 s. Only you see it.`, r: link('players', ['v'], { p: n }) };
}

function uptime(sec) {
  const h = Math.floor(sec / 3600);
  const m = Math.floor((sec % 3600) / 60);
  return h ? `${h} h ${m} min` : `${m} min`;
}

async function playerMap(t, env) {
  const s = env.server;
  if (!env.staff) throw new UserError('The map is for staff.');
  if (!atLeast(s.botcore, 1, 7)) throw new UserError('The map needs BotCore.Server 1.7 or newer on this server.');
  const text = String(await s.value('botcore where'));
  if (!/^where /.test(text)) throw new UserError(`BotCore could not look: ${text.replace(/^error\s*/, '')}`);
  const [head, ...rest] = text.split('\n');
  const found = [];
  for (const line of rest) {
    const m = line.match(/^(\d+) (-?[\d.]+) (-?[\d.]+) (-?[\d.]+) (-?\d+) (.+)$/);
    if (m) found.push({ name: m[6], x: Math.round(Number(m[2])), z: Math.round(Number(m[4])), hp: m[5] });
  }
  const me = found.find((p) => p.name.toLowerCase() === env.player.toLowerCase());
  if (me) found.sort((a, b) => Math.hypot(a.x - me.x, a.z - me.z) - Math.hypot(b.x - me.x, b.z - me.z));
  const rows = [];
  let used = 0;
  const at = found.length ? Math.min(env.at || 0, found.length - 1) : 0;
  for (const p of found.slice(at, at + (client19(env) ? env.n : 16))) {
    const r = row('', p.name, `${p.x},${p.z},${p.hp}`);
    used += Buffer.byteLength(JSON.stringify(r)) + 1;
    if (used > 560) break;
    rows.push(r);
  }
  const fps = (head.match(/fps=(\d+)/) || [])[1];
  const mem = (head.match(/mem=(\d+)/) || [])[1];
  const up = (head.match(/up=(\d+)/) || [])[1];
  const facts = [`${found.length} ${found.length === 1 ? 'player' : 'players'}`];
  if (fps) facts.push(`Server ${fps} fps`);
  if (mem && mem !== '0') facts.push(`${mem} MB used`);
  if (up) facts.push(`Up ${uptime(Number(up))}`);
  return { ok: true, title: 'Map', status: facts.join(', '), rows, total: found.length, at };
}

async function freeze(t, env, name, on) {
  const s = env.server;
  const key = `${s.id}:${name.toLowerCase()}`;
  const st = await s.stat(name, 'speed');
  if (on) {
    if (!t.frozen.has(key)) t.frozen.set(key, st.base);
    await s.setStat(name, st.name, 0);
  } else {
    const back = t.frozen.has(key) ? t.frozen.get(key) : st.base > 0 ? st.base : 1;
    t.frozen.delete(key);
    await s.setStat(name, st.name, back);
  }
  t.note(env, on ? 'freeze' : 'unfreeze', name, 'ok');
  return { ok: true, title: on ? 'Frozen' : 'Unfrozen', rows: [], text: on ? `${name} cannot walk until you unfreeze them.` : `${name} can walk again.` };
}

async function menuSpawn(t, env, q) {
  const hash = Number(q.h);
  if (!Number.isInteger(hash) || hash <= 0 || hash > 4294967295) throw new UserError('That prefab number is not valid.');
  const no = denied(hash);
  if (no) throw new UserError(`${no} is on the bot's do-not-spawn list: it keeps spawning other things into the save.`);
  const known = items.byHash(hash);
  const most = known && known.pickup ? 9999 : 5;
  const n = Number(q.n);
  if (!Number.isInteger(n) || n < 1 || n > most) throw new UserError(`Pick an amount from 1 to ${most}.`);
  const values = { player: env.player, item: String(hash), amount: n, via: 'menu' };
  if (q.m) values.material = String(q.m).slice(0, 40);
  if (q.f === '1') values.forged = true;
  if (q.l) values.label = String(q.l).slice(0, 40);
  const before = Date.now();
  const out = await t.run(env, 'spawn', 'spawn', null, values);
  const last = t.bot.spawns.last(env.server, t.actor(env));
  if (out.ok && last && last.at >= before && last.entries.length && env.pages.includes('move')) out.pick = `${last.entries[0].id}:${last.entries[0].hash}`;
  return out;
}

async function undoSpawn(t, env) {
  const r = await t.bot.spawns.undo(env.server, t.actor(env));
  t.note(env, 'unspawn', r.label, 'ok', `removed ${r.removed} of ${r.total}`);
  return { ok: true, title: 'Undone', rows: [], text: `Removed ${r.removed} of ${r.total} from ${r.label}.${r.skipped ? ` ${r.skipped} had changed and were left alone.` : ''}` };
}

function menuRows(t, env, what) {
  const why = t.menuBlock(env);
  if (why) return lines(why, true);
  const all = {
    prefab: row('prefab', 'Spawn a prefab', 'big menu, any prefab', { m: 'o' }),
    item: row('item', 'Spawn an item', 'big menu with pictures', { m: 'o' }),
    move: row('move', 'Move things', 'near you or just spawned', { m: 'o' }),
  };
  return what.filter((w) => w !== 'move' || env.pages.includes('move')).map((w) => all[w]);
}

function clientAt(env, major, minor) {
  const m = String(env.client || '').match(/^(\d+)\.(\d+)/);
  return Boolean(m) && (Number(m[1]) > major || (Number(m[1]) === major && Number(m[2]) >= minor));
}

function strLink(a, key, extra = {}) {
  return link('spawn', ['strings'], { a, s: key, ...extra });
}

function strDetail(x) {
  return `${x.item || 'item'}, ${x.data.length} characters`;
}

async function strHold(t, env) {
  if (!t.may(env, 'spawn', 'string', 'hold')) throw new UserError('Saving strings is for the server owner on this server.');
  const lib = t.bot.strings;
  const held = await lib.held(env.server, env.player);
  if (held.length === 0) {
    t.setSession(env.server, env.player, { mode: 'string', left: 1 });
    t.note(env, 'string hold', 'next pickup', 'ok');
    return { ok: true, title: 'Pick it up', rows: [], text: 'Your hands are empty. Pick up the item you want to keep in the next 5 minutes and it is saved.' };
  }
  const out = [];
  for (const e of held) {
    const r = await lib.capture(env.server, e, { by: `${env.player} (in game)`, from: 'held' });
    out.push(r.same ? `${r.item} is already saved as ${r.key}.` : `Saved ${r.item} as ${r.key}.`);
    t.note(env, 'string hold', `${r.item} ${e.Identifier}`, 'ok', `${r.key}, ${r.size} characters, held`);
  }
  return { ok: true, title: 'Saved', rows: [], text: out.join(' ') };
}

function strUp(t, env, q) {
  if (!t.may(env, 'spawn', 'string', 'save')) throw new UserError('Saving strings is for the server owner on this server.');
  const lib = t.bot.strings;
  const r = lib.part(env.server, env.player, { name: q.n, i: Number(q.i), of: Number(q.of), d: env.data });
  if (!r.done) return { ok: true, title: 'Strings', rows: [], text: `Got piece ${r.got} of ${r.of}.` };
  const saved = lib.put(env.server, r.key, r.text, { by: `${env.player} (in game)`, from: 'file' });
  t.note(env, 'string file', saved.key, 'ok', `${saved.size} characters${saved.replaced ? ', replaced' : ''}${saved.same ? ', same' : ''}`);
  return { ok: true, title: saved.key, rows: [], text: saved.same ? 'already saved' : saved.replaced ? 'replaced' : 'saved' };
}

function strDown(t, env, q) {
  if (!t.may(env, 'spawn', 'string', 'list')) throw new UserError('Saved strings are for the server owner on this server.');
  const r = t.bot.strings.piece(env.server, q.s, Number(q.i || 0));
  return { ok: true, title: r.key, rows: [], text: '', d: r.d, of: r.of };
}

function strOne(t, env, x) {
  const rows = [
    row(strLink('spawn', x.key), 'Spawn at me', 'in front of you', { c: 1 }),
    row(strLink('mail', x.key), 'Mail to me', 'to your mailbox'),
    row(strLink('for', x.key), 'Spawn for a player', 'pick who'),
  ];
  if (t.canType(env)) rows.push(row(`${strLink('rename', x.key)}&to=`, `name: ${x.key}`, 'New name (up to 32)', { m: 'k' }));
  if (clientAt(env, 1, 10)) rows.push(row(strLink('down', x.key), 'Copy to my strings file', 'BotCore.Client strings.txt', { m: 'g' }));
  rows.push(row(strLink('delete', x.key), 'Delete', 'from the saved strings', { c: 1, w: 1 }));
  return page(x.key, rows, { r: strLink('one', x.key), status: `${strDetail(x)}${x.by ? `, by ${x.by}` : ''}` });
}

async function strings(t, env, q) {
  if (!t.may(env, 'spawn', 'string', 'list')) throw new UserError('Saved strings are for the server owner on this server.');
  const a = String(q.a || '');
  if (a === 'hold') return strHold(t, env);
  if (a === 'up') return strUp(t, env, q);
  if (a === 'down') return strDown(t, env, q);
  const lib = t.bot.strings;
  if (a) {
    const x = lib.get(env.server, q.s);
    if (a === 'one') return strOne(t, env, x);
    if (a === 'spawn') return t.run(env, 'spawn', 'string', 'spawn', { saved: x.key, player: env.player });
    if (a === 'mail') return t.run(env, 'spawn', 'string', 'mail', { saved: x.key, name: env.player });
    if (a === 'delete') return t.run(env, 'spawn', 'string', 'delete', { saved: x.key });
    if (a === 'rename') {
      const to = String(q.to || '').trim();
      if (!to) throw new UserError('Type a new name.');
      return t.run(env, 'spawn', 'string', 'rename', { saved: x.key, to });
    }
    if (a === 'for') {
      if (q.p) return t.run(env, 'spawn', 'string', 'spawn', { saved: x.key, player: String(q.p).slice(0, 64) });
      const rows = t.online(env).map((n) => row(strLink('for', x.key, { p: n }), n, 'spawn it in front of them', { c: 1 }));
      return page(`${x.key} for`, rows, { r: strLink('for', x.key), status: rows.length ? '' : 'Nobody is online.' });
    }
    throw new UserError('That strings button is not known.');
  }
  const all = lib.list(env.server);
  const rows = [row(link('spawn', ['strings'], { a: 'hold' }), 'Save what you hold', 'or the next item you pick up')];
  if (clientAt(env, 1, 10)) rows.push(row(link('spawn', ['strings'], { a: 'up' }), 'Add from my strings file', 'BotCore.Client strings.txt', { m: 'f' }));
  for (const x of all) rows.push(row(strLink('one', x.key), x.key, strDetail(x)));
  return page('Saved strings', rows, { r: 'spawn/strings', status: all.length ? `${all.length} saved` : 'None saved yet.' });
}

async function spawn(t, env, verb, q) {
  if (verb === 'menu') return menuSpawn(t, env, q);
  if (verb === 'undo') return undoSpawn(t, env);
  if (verb === 'strings') return strings(t, env, q);
  const last = t.bot.spawns.last(env.server, t.actor(env));
  const rows = [
    ...menuRows(t, env, ['item', 'prefab', 'move']),
    row(link('spawn', ['undo']), 'Undo last spawn', last ? last.label : 'nothing in the last 10 minutes', { c: 1 }),
    row(link('spawn', ['w', 'spawn', NONE], { player: env.player, amount: 1 }), 'Spawn by form', 'at you or a player'),
    row(link('spawn', ['w', 'mail', NONE], { player: env.player, amount: 1 }), 'Mail an item', 'to a mailbox, stacks come in pouches'),
  ];
  if (t.may(env, 'spawn', 'kit', 'give')) rows.push(row(link('spawn', ['w', 'kit', 'give'], { player: env.player }), 'Give a kit', 'a saved set of items'));
  if (t.may(env, 'spawn', 'string', 'list')) rows.push(row(link('spawn', ['strings']), 'Saved strings', 'exact items: save, spawn, mail'));
  return page('Spawn', rows, { r: 'spawn' });
}

function moveNumbers(q) {
  const id = Number(q.id);
  const hash = Number(q.h);
  if (!Number.isInteger(id) || id <= 0 || !Number.isInteger(hash) || hash < 0) throw new UserError('Pick something to move first.');
  return { id, hash };
}

async function move(t, env, verb, q) {
  const s = env.server;
  const actor = t.actor(env);
  if (verb === 'near') {
    if (!atLeast(s.botcore, 1, 7)) throw new UserError('Near me needs BotCore.Server 1.7 or newer on this server.');
    const text = String(await s.value(`botcore near ${quoteName(env.player)} 8 30`));
    if (/^error/.test(text)) throw new UserError(`BotCore could not look: ${text.replace(/^error\s*/, '')}`);
    const rows = [];
    for (const line of text.split('\n').slice(1)) {
      const m = line.match(/^(\d+) (\d+) ([\d.]+) (.+)$/);
      if (m) rows.push(row(`${m[1]}:${m[2]}`, m[4], `${m[3]} m`));
    }
    return page('Near me', rows, { r: 'move/near', status: rows.length ? '' : 'Nothing to move within 8 m.' });
  }
  if (verb === 'find') {
    if (!atLeast(s.botcore, 1, 7)) throw new UserError('Find nearest needs BotCore.Server 1.7 or newer on this server.');
    const hash = Number(q.h);
    if (!Number.isInteger(hash) || hash <= 0) throw new UserError('Pick something in the list first.');
    const text = String(await s.value(`botcore near ${quoteName(env.player)} 500 6 ${hash}`));
    if (/^error/.test(text)) throw new UserError(`BotCore could not look: ${text.replace(/^error\s*/, '')}`);
    const rows = [];
    for (const line of text.split('\n').slice(1)) {
      const m = line.match(/^(\d+) (\d+) ([\d.]+) (.+)$/);
      if (m && Number(m[2]) === hash) rows.push(row(`${m[1]}:${m[2]}`, m[4], `${m[3]} m`));
    }
    return page('Nearest', rows, { r: link('move', ['find'], { h: hash }), status: rows.length ? `Nearest ${rows[0].t} first.` : 'None of those within 500 m.' });
  }
  if (verb === 'remove') {
    const { id, hash } = moveNumbers(q);
    const r = await t.bot.spawns.remove(s, id, hash);
    t.note(env, 'remove', `${r.name || id} ${id}`, 'ok', `prefab ${hash} at ${r.pos.map((v) => v.toFixed(2)).join(',')}`);
    return { ok: true, title: 'Removed', rows: [], text: `${r.name || 'It'} is removed.` };
  }
  if (verb === 'recent') {
    const list = t.bot.spawns.recent(s, actor);
    const rows = list.map((e) => row(`${e.id}:${e.hash}`, e.name || `Prefab ${e.hash}`, `${Math.max(1, Math.round((Date.now() - e.at) / 60000))} min ago`));
    return page('Recently spawned', rows, { r: 'move/recent', status: rows.length ? '' : 'Nothing you spawned in the last 10 minutes.' });
  }
  if (verb === 'do') {
    const { id, hash } = moveNumbers(q);
    const dir = String(q.dir || '');
    if (!DIRS.includes(dir)) throw new UserError('Unknown move.');
    const step = Math.round(Number(q.step) * 1000) / 1000;
    const deg = Math.round(Number(q.deg) * 10) / 10;
    if (!(step >= 0.005 && step <= 10) || !(deg >= 0.5 && deg <= 180)) throw new UserError('Steps go from 0.005 to 10 m and turns from 0.5 to 180 degrees.');
    const yaw = Number(q.yaw);
    const r = await t.bot.spawns.move(s, actor, id, hash, dir, step, deg, Number.isFinite(yaw) ? yaw : 0);
    t.note(env, 'move', `${r.name || id} ${id}`, 'ok', `${r.label} to ${r.pos.map((v) => v.toFixed(2)).join(',')} rot ${r.rot.map((v) => v.toFixed(0)).join(',')}`);
    return { ok: true, title: 'Moved', rows: [], text: `${r.name || 'It'} ${r.label}.` };
  }
  if (verb === 'set') {
    const { id, hash } = moveNumbers(q);
    const r = await t.bot.spawns.set(s, actor, id, hash, String(q.p || '').split(','), String(q.e || '').split(','));
    const at = r.pos.map((v) => v.toFixed(2)).join(',');
    t.note(env, 'move', `${r.name || id} ${id}`, 'ok', `dragged ${r.far.toFixed(2)} m to ${at} rot ${r.rot.map((v) => v.toFixed(0)).join(',')}`);
    return { ok: true, title: 'Moved', rows: [], text: `${r.name || 'It'} is placed.` };
  }
  if (verb === 'undo') {
    const { id, hash } = moveNumbers(q);
    const r = await t.bot.spawns.undoMove(s, actor, id, hash);
    t.note(env, 'move undo', `${r.name || id} ${id}`, 'ok', `back to ${r.pos.map((v) => v.toFixed(2)).join(',')}`);
    return { ok: true, title: 'Moved back', rows: [], text: `${r.name || 'It'} is back where it started.` };
  }
  const rows = [...menuRows(t, env, ['move']), ...lines('The move menu lists things near you and what you spawned in the last 10 minutes. Move them with the handles, by compass steps, or by steps where you look.')];
  return page('Move', rows, { r: 'move' });
}

async function cleanup(t, env, verb, q) {
  const s = env.server;
  if (verb === 'n') {
    return page('Clear near me', RADII.map((r) => row(link('cleanup', ['nc'], { r }), `Within ${r} m`, 'count first, then clear')), { status: 'Loose items on the ground only', r: 'cleanup/n' });
  }
  if (verb === 'nc' || verb === 'nr') {
    if (!atLeast(s.botcore, 1, 6)) throw new UserError('Clear near me needs BotCore 1.6 on the server.');
    const r = Math.min(50, Math.max(1, Number.parseInt(q.r, 10) || 10));
    const run = verb === 'nr';
    const res = await s.run(`botcore sweep near ${quoteName(env.player)} ${r} ${run ? 'run' : 'count'}`, { timeout: 60000 });
    const text = String(res.resultString || '');
    const head = text.split('\n')[0];
    const m = head.match(/(\d+) loose item/);
    const count = m ? Number(m[1]) : 0;
    const list = text.split('\n').slice(1).map((l) => l.trim().match(/^(\d+)\s+(.+)$/)).filter(Boolean).slice(0, 12).map((x) => `${x[2]} x${x[1]}`).join(', ');
    if (run) {
      t.note(env, 'clear near', `${r} m`, 'ok', head);
      const done = head.match(/CLEARED (\d+)/);
      return { ok: true, title: 'Cleared', rows: [], text: `${done ? done[1] : count} loose items within ${r} m are gone.` };
    }
    if (count === 0) return { ok: true, title: 'Nothing to clear', rows: [], text: `No loose items within ${r} m.` };
    return { ok: true, title: `${count} items within ${r} m`, rows: [row(link('cleanup', ['nr'], { r }), 'Clear them', 'they are gone for good', { c: 1, w: 1, m: 's' })], text: list };
  }
  if (verb === 'd' || verb === 'ds') {
    if (verb === 'ds') {
      const n = Math.min(50, Math.max(0, Number.parseInt(q.n, 10) || 0));
      t.setSession(s, env.player, n ? { mode: 'destroy', left: n } : null);
      t.note(env, 'destroy on pickup', n ? `${n} items` : 'off', 'ok');
    }
    const cur = t.session(s, env.player);
    const status = cur && cur.mode === 'destroy' ? `On: the next ${cur.left} you pick up are destroyed` : 'Off';
    const rows = [1, 5, 10].map((n) => row(link('cleanup', ['ds'], { n }), `Destroy the next ${n}`, 'for 5 minutes', { m: 's', w: 1 }));
    rows.push(row(link('cleanup', ['ds'], { n: 0 }), 'Stop', 'pick up normally again', { m: 's' }));
    return page('Destroy what I pick up', rows, { status, r: 'cleanup/d' });
  }
  if (verb === 'i' || verb === 'is') {
    if (verb === 'is') t.setSession(s, env.player, q.on === '1' ? { mode: 'info', left: 0 } : null);
    const cur = t.session(s, env.player);
    const on = Boolean(cur && cur.mode === 'info');
    return page('What is this item?', [
      row(link('cleanup', ['is'], { on: 1 }), 'On for 5 minutes', 'pick up items to see name and code', { m: 's' }),
      row(link('cleanup', ['is'], { on: 0 }), 'Off', '', { m: 's' }),
    ], { status: on ? 'On: pick something up' : 'Off', r: 'cleanup/i' });
  }
  if (verb === 'r') {
    const rules = Object.keys(t.bot.cleanup.rules(s)).sort();
    const rows = rules.map((name) => row(link('cleanup', ['rv'], { n: name }), name, ''));
    return page('Cleanup rules', rows.length ? rows : lines('No cleanup rules yet. Add them on Discord with /cleanup.'), { r: 'cleanup/r' });
  }
  if (verb === 'rv') {
    const name = String(q.n || '');
    return page(name, [
      row(link('cleanup', ['x', 'cleanup', 'preview'], { rule: name }), 'Preview', 'count what it would remove'),
      row(link('cleanup', ['x', 'cleanup', 'run'], { rule: name }), 'Run now', 'remove the loose items', { c: 1, w: 1 }),
    ], { r: link('cleanup', ['rv'], { n: name }) });
  }
  const rows = [
    row('cleanup/n', 'Clear near me', 'loose items around you'),
    row('cleanup/d', 'Destroy what I pick up', 'the next few items you grab'),
    row('cleanup/i', 'What is this item?', 'name and code of what you grab'),
    row('cleanup/r', 'Cleanup rules', 'preview or run one now'),
  ];
  if (t.may(env, 'cleanup', 'cleanup', 'sweep')) rows.push(row(link('cleanup', ['w', 'cleanup', 'sweep']), 'Sweep an item', 'every loose one on the server'));
  return page('Cleanup', rows, { r: 'cleanup' });
}

async function server(t, env) {
  const x = (cmd, sub, values, label, d, extra = {}) => (t.may(env, 'server', cmd, sub) ? row(link('server', ['x', cmd, sub || NONE], values), label, d, extra) : null);
  const w = (cmd, sub, label, d) => (t.may(env, 'server', cmd, sub) ? row(link('server', ['w', cmd, sub || NONE]), label, d) : null);
  const rows = [
    x('status', null, {}, 'Status', 'players and uptime'),
    x('time', 'day', {}, 'Daytime', 'skip to morning'),
    x('time', 'night', {}, 'Night', 'skip to night'),
    x('save', 'now', {}, 'Save now', '', { c: 1 }),
    x('save', 'backup', {}, 'Backup', 'copy the save', { c: 1 }),
    x('restart', null, { warning: 60 }, 'Restart in 1 minute', 'players get a warning', { c: 1, w: 1 }),
    x('restart', null, { warning: 300 }, 'Restart in 5 minutes', 'players get a warning', { c: 1, w: 1 }),
    x('shutdown', null, { warning: 60 }, 'Shut down in 1 minute', 'nobody starts it again', { c: 1, w: 1 }),
    w('festival', 'start', 'Start a festival', ''),
    w('festival', 'stop', 'Stop a festival', ''),
    atLeast(env.server.botcore, 1, 11) ? x('event', 'fireworks', { seconds: 30 }, 'Fireworks', 'over the Town Hall for 30 seconds') : null,
    x('schedule', 'list', {}, 'Scheduled restarts', 'when the next one comes'),
    x('announce', 'list', {}, 'Announcements', 'what repeats in chat'),
    x('settings', 'show', {}, 'Server settings', 'the main values'),
  ].filter(Boolean);
  return page('Server', rows, { r: 'server' });
}

async function commands(t, env, verb, q) {
  const forms = t.forms;
  const visible = forms.leaves().filter((l) => forms.visible(env, 'commands', l));
  const wizard = (l, extra = {}) => link('commands', ['w', l.name, l.sub || NONE], extra);
  if (verb === 'on') {
    const who = String(q.p || '');
    const list = visible.filter((l) => l.options.some((o) => o.name === 'player' && o.kind === 'player'));
    return page(`Commands for ${who}`, list.map((l) => row(wizard(l, { player: who }), l.title, l.description)), { r: link('commands', ['on'], { p: who }) });
  }
  if (verb === 'c') {
    const name = String(q.c || '');
    const list = visible.filter((l) => l.name === name);
    return page(`/${name}`, list.map((l) => row(wizard(l), l.sub || l.name, l.description)), { r: link('commands', ['c'], { c: name }) });
  }
  const names = [...new Set(visible.map((l) => l.name))];
  const cmdRow = (n) => {
    const subs = visible.filter((l) => l.name === n);
    if (subs.length === 1 && !subs[0].sub) return row(wizard(subs[0]), `/${n}`, subs[0].description);
    return row(link('commands', ['c'], { c: n }), `/${n}`, `${subs.length} choices`);
  };
  if (verb === 'g') {
    const i = Number.parseInt(q.i, 10);
    const known = new Set(GROUPS.flatMap((g) => g[1]));
    const group = GROUPS[i];
    const list = group ? group[1].filter((n) => names.includes(n)) : names.filter((n) => !known.has(n));
    return page(group ? group[0] : 'More', list.map(cmdRow), { r: link('commands', ['g'], { i: q.i }) });
  }
  const rows = [];
  GROUPS.forEach(([title, list], i) => {
    const n = list.filter((c) => names.includes(c)).length;
    if (n) rows.push(row(link('commands', ['g'], { i }), title, `${n} command${n === 1 ? '' : 's'}`));
  });
  const known = new Set(GROUPS.flatMap((g) => g[1]));
  const extra = names.filter((n) => !known.has(n)).length;
  if (extra) rows.push(row(link('commands', ['g'], { i: 'more' }), 'More', `${extra} command${extra === 1 ? '' : 's'}`));
  if (env.pages.includes('spawn') && !t.menuBlock(env)) rows.unshift(row('prefab', 'Spawn and move menu', 'prefabs, items and moving things', { m: 'o' }));
  if (env.staff && env.pages.includes('players') && !t.menuBlock(env)) rows.unshift(...roomRows(env));
  return page('Commands', rows.length ? rows : lines('No commands for you here.'), { r: 'commands' });
}

function freeKey(doc, player) {
  const base = String(player || 'me').toLowerCase().replace(/[^a-z0-9_-]/g, '').slice(0, 24) || 'me';
  for (let i = 1; i < 500; i += 1) if (!own(doc, `${base}-${i}`)) return `${base}-${i}`;
  throw new UserError('Too many saved with your name. Delete some first.');
}

function typedKey(v) {
  return String(v || '').trim().toLowerCase().replace(/\s+/g, '-').replace(/[^a-z0-9_-]/g, '').slice(0, 32);
}

function kitText(kit) {
  const parts = (kit.items || []).map((x) => `${x.count} x ${x.name}`);
  for (const x of kit.strings || []) parts.push(x.item);
  return parts.join(', ') || 'nothing';
}

function buffText(b) {
  return Object.entries(b.stats || {}).map(([n, v]) => `${n} ${v}`).join(', ') || 'nothing';
}

async function kits(t, env, verb, q) {
  const s = env.server;
  const may = (cmd, sub) => t.may(env, 'kits', cmd, sub);
  const go = (cmd, sub, values) => t.run(env, 'kits', cmd, sub, values);
  const kitDoc = () => t.bot.store.get(`server-${s.id}-kits`, {});
  const buffDoc = () => t.bot.store.get(`server-${s.id}-buffs`, {});
  const kitOf = () => {
    const k = own(kitDoc(), String(q.k || '').toLowerCase());
    if (!k) throw new UserError('That kit is gone.');
    return k;
  };
  const buffOf = () => {
    const b = own(buffDoc(), String(q.b || '').toLowerCase());
    if (!b) throw new UserError('That buff is gone.');
    return b;
  };
  const who = (base, extra, label) => {
    const rows = t.online(env).map((n) => row(link('kits', [base], { ...extra, p: n }), n === env.player ? `Me (${n})` : n, label, { c: 1 }));
    return rows.length ? rows : lines('Nobody is online.');
  };
  switch (verb) {
    case 'ks': {
      if (!may('kit', 'save')) throw new UserError('Saving kits is not for your role on this server.');
      const name = typedKey(q.n) || freeKey(kitDoc(), env.player);
      return result(await go('kit', 'save', { name, player: env.player }), 'Kit saved');
    }
    case 'kl': {
      const list = Object.keys(kitDoc()).sort(byName);
      const rows = list.map((k) => row(link('kits', ['k'], { k }), k, kitText(kitDoc()[k]).slice(0, 60)));
      return page('Kits', rows.length ? rows : lines('No kits yet. Save what you carry to make one.'), { r: 'kits/kl', status: list.length ? `${list.length} saved` : '' });
    }
    case 'k': {
      const kit = kitOf();
      const k = String(q.k).toLowerCase();
      const rows = [];
      if (may('kit', 'give')) {
        rows.push(row(link('kits', ['kg'], { k, p: env.player }), 'Give to me', 'it appears in front of you', { c: 1 }));
        rows.push(row(link('kits', ['kp'], { k }), 'Give to a player', 'pick who'));
        if (s.botcore) rows.push(row(link('kits', ['kg'], { k, p: env.player, m: 1 }), 'Mail to me', 'it waits in your mailbox', { c: 1 }));
      }
      if (may('kit', 'rename') && t.canType(env)) rows.push(row(`${link('kits', ['kr'], { k })}&to=`, `name: ${k}`, 'New name (up to 32)', { m: 'k' }));
      if (may('kit', 'delete')) rows.push(row(link('kits', ['kd'], { k }), 'Delete', 'the kit is gone', { c: 1, w: 1 }));
      rows.push(...lines(kitText(kit)));
      return page(`Kit ${k}`, rows, { r: link('kits', ['k'], { k }) });
    }
    case 'kp':
      kitOf();
      if (!may('kit', 'give')) throw new UserError('Giving kits is not for your role on this server.');
      return page('Give the kit to', who('kg', { k: String(q.k).toLowerCase() }, 'appears in front of them'), { r: link('kits', ['kp'], { k: q.k }) });
    case 'kg': {
      kitOf();
      const p = String(q.p || env.player);
      if (!isSafeName(p)) throw new UserError('Pick a player.');
      return result(await go('kit', 'give', { kit: String(q.k).toLowerCase(), player: p, mail: q.m ? true : null }), 'Kit');
    }
    case 'kr': {
      kitOf();
      const to = typedKey(q.to);
      if (!to) throw new UserError('Type a new name.');
      return result(await go('kit', 'rename', { kit: String(q.k).toLowerCase(), name: to }), 'Kit renamed');
    }
    case 'kd':
      kitOf();
      return result(await go('kit', 'delete', { kit: String(q.k).toLowerCase() }), 'Kit deleted');
    case 'bs': {
      if (!may('buff', 'save')) throw new UserError('Saving buffs is not for your role on this server.');
      const name = typedKey(q.n) || freeKey(buffDoc(), env.player);
      return result(await go('buff', 'save', { name, player: env.player }), 'Buff saved');
    }
    case 'bl': {
      const list = Object.keys(buffDoc()).sort(byName);
      const rows = list.map((b) => row(link('kits', ['b'], { b }), b, buffText(buffDoc()[b]).slice(0, 60)));
      return page('Buffs', rows.length ? rows : lines('No buffs yet. Save the buffs you have to make one.'), { r: 'kits/bl', status: list.length ? `${list.length} saved` : '' });
    }
    case 'b': {
      const buff = buffOf();
      const b = String(q.b).toLowerCase();
      const rows = [];
      if (may('buff', 'give')) {
        rows.push(row(link('kits', ['bg'], { b, p: env.player }), 'Apply to me', 'your stats change now', { c: 1 }));
        rows.push(row(link('kits', ['bp'], { b }), 'Apply to a player', 'pick who'));
      }
      if (may('buff', 'rename') && t.canType(env)) rows.push(row(`${link('kits', ['br'], { b })}&to=`, `name: ${b}`, 'New name (up to 32)', { m: 'k' }));
      if (may('buff', 'delete')) rows.push(row(link('kits', ['bd'], { b }), 'Delete', 'the buff is gone', { c: 1, w: 1 }));
      rows.push(...lines(buffText(buff)));
      return page(`Buff ${b}`, rows, { r: link('kits', ['b'], { b }) });
    }
    case 'bp':
      buffOf();
      if (!may('buff', 'give')) throw new UserError('Giving buffs is not for your role on this server.');
      return page('Apply the buff to', who('bg', { b: String(q.b).toLowerCase() }, 'their stats change now'), { r: link('kits', ['bp'], { b: q.b }) });
    case 'bg': {
      buffOf();
      const p = String(q.p || env.player);
      if (!isSafeName(p)) throw new UserError('Pick a player.');
      return result(await go('buff', 'give', { buff: String(q.b).toLowerCase(), player: p }), 'Buff');
    }
    case 'bc': {
      const p = String(q.p || '');
      if (!p) return page('Clear whose buff?', who('bc', {}, 'their stats from before go back'), { r: 'kits/bc' });
      if (!isSafeName(p)) throw new UserError('Pick a player.');
      return result(await go('buff', 'clear', { player: p }), 'Buff cleared');
    }
    case 'br': {
      buffOf();
      const to = typedKey(q.to);
      if (!to) throw new UserError('Type a new name.');
      return result(await go('buff', 'rename', { buff: String(q.b).toLowerCase(), name: to }), 'Buff renamed');
    }
    case 'bd':
      buffOf();
      return result(await go('buff', 'delete', { buff: String(q.b).toLowerCase() }), 'Buff deleted');
    default: {
      const rows = [];
      if (may('kit', 'save')) rows.push(row('kits/ks', 'Save what I carry', 'hands, belt and back as a kit', { c: 1 }));
      if (may('kit', 'save') && t.canType(env)) rows.push(row('kits/ks?n=', 'Save what I carry as', 'type a name (up to 32)', { m: 'k' }));
      if (may('kit', 'list')) rows.push(row('kits/kl', 'Kits', `${Object.keys(kitDoc()).length} saved: give, mail, delete`));
      if (may('buff', 'save')) rows.push(row('kits/bs', 'Save my buffs', 'the stats you have now as a buff', { c: 1 }));
      if (may('buff', 'save') && t.canType(env)) rows.push(row('kits/bs?n=', 'Save my buffs as', 'type a name (up to 32)', { m: 'k' }));
      if (may('buff', 'list')) rows.push(row('kits/bl', 'Buffs', `${Object.keys(buffDoc()).length} saved: apply, delete`));
      if (may('buff', 'clear')) rows.push(row('kits/bc', 'Clear a buff', 'put back the stats from before'));
      return page('Kits and buffs', rows.length ? rows : lines('Nothing here for your role.'), { r: 'kits' });
    }
  }
}

module.exports = { shop, sell, me, plots, actions, players, spawn, kits, move, cleanup, server, commands };
