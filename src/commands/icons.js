const { SlashCommandBuilder } = require('discord.js');
const { addName, addChoice, addPlayer } = require('../core/opts');
const { UserError, safeKey, own } = require('../game/text');

const KINDS = [{ name: 'job', value: 'job' }, { name: 'staff', value: 'staff' }];

function roles(s) {
  s.addRoleOption((o) => o.setName('role').setDescription('Players with this Discord role (they need /link)').setRequired(false));
  return addName(s, 'gamerole', 'Or players with this game role, like admin', { required: false, max: 40 });
}

function iconName(s, required = true, description = 'Icon name from /icons list') {
  return addName(s, 'icon', description, { required, auto: true, max: 32 });
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('icons')
    .setDescription('Job and staff icons beside player names, seen by players with BotCore.Client 1.11 or newer')
    .addSubcommand((s) => s.setName('list').setDescription('The icons, who gets them, and the pictures'))
    .addSubcommand((s) => roles(addChoice(iconName(addName(s.setName('set').setDescription('Make an icon, and give it to a Discord role or game role'), 'picture', 'Picture from the icons folder', { auto: true, max: 24 }), false), 'kind', 'Staff icons win over job icons (default from the picture)', KINDS, { required: false })))
    .addSubcommand((s) => roles(iconName(s.setName('remove').setDescription('Take a role off an icon, or with no role remove the icon'))))
    .addSubcommand((s) => iconName(addPlayer(s.setName('give').setDescription('Give one player an icon, no role needed'), { description: 'In-game name' }), true, 'Icon or picture name'))
    .addSubcommand((s) => addPlayer(s.setName('take').setDescription('Take a given icon off a player'), { description: 'In-game name' }))
    .addSubcommand((s) => roles(addPlayer(s.setName('hide').setDescription('Show no icon for a player or a role'), { required: false, description: 'In-game name' })))
    .addSubcommand((s) => roles(addPlayer(s.setName('show').setDescription('Show icons again for a player or a role'), { required: false, description: 'In-game name' })))
    .addSubcommand((s) => addPlayer(s.setName('who').setDescription('Which icon a player shows now'))),
  access: { list: 'everyone', who: 'everyone', '*': 'admin' },
  public: ['list'],

  async autocomplete(ctx, focused) {
    if (!ctx.server) return [];
    const q = String(focused.value).toLowerCase();
    const icons = ctx.bot.icons;
    if (focused.name === 'picture') {
      return [...icons.pictures().values()].filter((p) => p.value.includes(q) || p.name.toLowerCase().includes(q))
        .slice(0, 25).map((p) => ({ name: `${p.name} (${p.kind})`.slice(0, 100), value: p.value }));
    }
    if (focused.name !== 'icon') return [];
    const out = Object.entries(icons.doc(ctx.server).entries)
      .filter(([k, e]) => k.includes(q) || e.name.toLowerCase().includes(q))
      .map(([k, e]) => ({ name: `${e.name} (${e.kind})`.slice(0, 100), value: k }));
    if (ctx.sub === 'give') {
      for (const p of icons.pictures().values()) {
        if (out.some((o) => o.value === p.value) || !(p.value.includes(q) || p.name.toLowerCase().includes(q))) continue;
        out.push({ name: `${p.name} (${p.kind}, picture)`.slice(0, 100), value: p.value });
      }
    }
    return out.slice(0, 25);
  },

  async run(ctx) {
    const s = ctx.needServer();
    const icons = ctx.bot.icons;
    const d = icons.doc(s);
    if (ctx.sub === 'list') {
      const list = icons.entries(s);
      const old = s.botcoreAtLeast && s.botcoreAtLeast(1, 9) ? '' : '\n\nThis server does not run BotCore.Server 1.9 or newer yet, so nobody sees them until it does.';
      const folder = s.botcoreAtLeast && s.botcoreAtLeast(1, 10) ? '' : '\nPictures reach players once the server runs BotCore.Server 1.10.';
      const lines = list.map((e) => `**${e.name}** (${e.kind}, picture ${icons.pictureName(e.picture)}): ${icons.rolesText(e)}`);
      const given = Object.values(d.players).map((g) => `${g.name}: ${(own(d.entries, g.icon) || { name: g.icon }).name}`);
      const pics = [...icons.pictures().values()].map((p) => p.value).join(', ');
      return ctx.info('Icons', [
        lines.join('\n') || 'No icons yet. Add one with /icons set.',
        given.length ? `Given to players: ${given.join(', ')}` : '',
        `Hidden: ${icons.hiddenText(s)}`,
        'A player shows one icon beside their name: a staff icon if they have one, else their job icon. A Discord role is enough; no game role is needed.',
        `${pics ? `Pictures: ${pics}. To add or change one, put` : 'No pictures yet. To add one, put'} a PNG in the bot's icons folder (${icons.folder}).${folder}${old}`,
      ].filter(Boolean).join('\n'));
    }
    if (ctx.sub === 'who') {
      const name = ctx.player();
      const got = await icons.of(s, name);
      if (got.hidden) return ctx.info(name, 'Hidden: no icon shows.');
      const one = icons.shown(got);
      return ctx.info(name, one ? `Shows **${one.name}** (${one.kind})${got.given === one ? ', given to them' : ''}.` : 'No icon.');
    }
    if (ctx.sub === 'give') {
      const name = ctx.player();
      const e = icons.give(s, name, ctx.opt('icon'));
      ctx.note(`${name} ${e.name}`);
      return ctx.ok('Icon given', `${name} shows **${e.name}** (${e.kind}). ${e.kind === 'job' ? 'A staff icon from a role still wins over it.' : ''}`.trim());
    }
    if (ctx.sub === 'take') {
      const name = ctx.player();
      icons.take(s, name);
      ctx.note(name);
      return ctx.ok('Icon taken', `${name} no longer has a given icon. Icons from roles still show.`);
    }
    const picked = ctx.bot.economy.limitsOf(ctx);
    if (ctx.sub === 'hide' || ctx.sub === 'show') {
      const player = ctx.opt('player') ? ctx.player() : null;
      if (!player && !picked.length) throw new UserError('Pick a player, a Discord role or a game role.');
      icons.hide(s, { player, picked }, ctx.sub === 'hide');
      ctx.note(icons.hiddenText(s));
      return ctx.ok(ctx.sub === 'hide' ? 'Icons hidden' : 'Icons shown', `Hidden now: ${icons.hiddenText(s)}.`);
    }
    if (ctx.sub === 'set') {
      const pic = icons.picture(ctx.opt('picture'));
      if (!pic) throw new UserError(icons.missing());
      const key = safeKey(ctx.opt('icon') || pic.value);
      const was = own(d.entries, key);
      const label = was && !ctx.opt('icon') ? was.name : String(ctx.opt('icon') || pic.name).slice(0, 32);
      const kind = ctx.opt('kind') || (was ? was.kind : pic.kind);
      const e = icons.set(s, key, pic.value, kind, label, picked);
      ctx.note(`${e.name}: ${icons.rolesText(e)}`);
      const linked = (e.only || []).some((r) => r.k.startsWith('d:')) ? '\nDiscord roles count for players who linked their account with /link.' : '';
      const none = (e.only || []).length ? '' : '\nGive it to players with /icons give.';
      return ctx.ok('Icon set', `**${e.name}** (${e.kind}, picture ${pic.name}) shows for ${icons.rolesText(e)}.${linked}${none}`);
    }
    const key = safeKey(ctx.opt('icon'));
    const left = icons.remove(s, key, picked);
    ctx.note(left ? `${left.name}: ${icons.rolesText(left)}` : key);
    return ctx.ok(left ? 'Role taken off' : 'Icon removed', left ? `**${left.name}** now shows for ${icons.rolesText(left)}.` : `The icon ${key} is gone.`);
  },
};
