const { SlashCommandBuilder } = require('discord.js');
const { addPlayer, addName } = require('../core/opts');
const { UserError } = require('../game/text');
const { check } = require('../features/strings');

const SHOWN = 40;

function data(s, required) {
  return s.addStringOption((o) => o.setName('data').setDescription('The save string').setRequired(required).setMaxLength(6000));
}

function saved(s, { required = false, description = 'A saved string' } = {}) {
  return addName(s, 'saved', description, { required, auto: true });
}

function who(ctx) {
  return (ctx.user && ctx.user.tag) || '';
}

function pick(ctx, s) {
  const raw = ctx.opt('data');
  if (raw) return { text: check(raw), key: null };
  const name = ctx.opt('saved');
  if (!name) throw new UserError('Give a saved string or paste the save string itself.');
  const x = ctx.bot.strings.get(s, name);
  return { text: x.data, key: x.key };
}

function line(x) {
  return `**${x.key}**: ${x.item || 'item'}, ${x.data.length} characters${x.by ? `, by ${x.by}` : ''}`;
}

module.exports = {
  data: new SlashCommandBuilder()
    .setName('string')
    .setDescription('Save strings: keep exact items and make them again')
    .addSubcommand((s) => data(saved(addPlayer(s.setName('spawn').setDescription('Spawn it in front of an online player'))), false))
    .addSubcommand((s) => data(saved(addName(s.setName('mail').setDescription("Send it to a player's mailbox (needs BotCore)"), 'name', 'In-game name, online or not')), false))
    .addSubcommand((s) => data(addName(s.setName('save').setDescription('Keep a save string under a name'), 'saved', 'Name for it'), true))
    .addSubcommand((s) => saved(addPlayer(s.setName('hold').setDescription('Save what a player holds in their hands')), { description: 'Name for it (default: the item)' }))
    .addSubcommand((s) => s.setName('list').setDescription('Every saved string'))
    .addSubcommand((s) => addName(saved(s.setName('rename').setDescription('Rename a saved string'), { required: true }), 'to', 'New name'))
    .addSubcommand((s) => saved(s.setName('delete').setDescription('Delete a saved string'), { required: true })),
  access: 'owner',

  async run(ctx) {
    const s = ctx.needServer();
    const lib = ctx.bot.strings;
    if (ctx.sub === 'list') {
      const all = lib.list(s);
      const shown = all.slice(0, SHOWN).map(line);
      if (all.length > SHOWN) shown.push(`and ${all.length - SHOWN} more`);
      return ctx.info('Saved strings', shown.join('\n') || 'No saved strings yet. Keep one with /string save or /string hold, or on the tablet under Spawn.');
    }
    if (ctx.sub === 'save') {
      const r = lib.put(s, ctx.opt('saved'), ctx.opt('data'), { by: who(ctx), from: 'discord' });
      ctx.note(`${r.key}: ${r.size} characters`);
      if (r.same) return ctx.ok('Already saved', `**${r.key}** already holds that save string.`);
      return ctx.ok(r.replaced ? 'String replaced' : 'String saved', `**${r.key}**, ${r.size} characters. Spawn it with /string spawn or on the tablet.`);
    }
    if (ctx.sub === 'hold') {
      ctx.needOnline();
      const name = ctx.player();
      const held = await lib.held(s, name);
      if (held.length === 0) throw new UserError(`${name} holds nothing in their hands.`);
      const out = [];
      for (const e of held.slice(0, ctx.opt('saved') ? 1 : 2)) {
        const r = await lib.capture(s, e, { by: who(ctx), from: 'held', name: ctx.opt('saved') || null });
        out.push(r.same ? `${r.item}: already saved as **${r.key}**` : `${r.item}: saved as **${r.key}**, ${r.size} characters`);
      }
      ctx.note(`${name}: ${out.join('; ')}`);
      return ctx.ok('Saved', out.join('\n'));
    }
    if (ctx.sub === 'rename') {
      const r = lib.rename(s, ctx.opt('saved'), ctx.opt('to'));
      ctx.note(`${r.from} to ${r.key}`);
      return ctx.ok('Renamed', `**${r.from}** is now **${r.key}**.`);
    }
    if (ctx.sub === 'delete') {
      const x = lib.remove(s, ctx.opt('saved'));
      ctx.note(`${x.key}: ${x.data.length} characters`);
      return ctx.ok('Deleted', `**${x.key}** is gone.`);
    }
    ctx.needOnline();
    const { text, key } = pick(ctx, s);
    const what = key ? `**${key}**` : 'The item';
    if (ctx.sub === 'spawn') {
      const name = ctx.player();
      await s.run(`spawn string "${name}" ${text}`);
      ctx.note(`${name}: ${key || 'pasted'}, ${text.length} characters`);
      return ctx.ok('Spawned', `${what} appeared in front of ${name}.`);
    }
    const user = await s.lookup(ctx.name('name'));
    await s.run(`trade post-string "${user.username}" ${text}`);
    ctx.note(`${user.username}: ${key || 'pasted'}, ${text.length} characters`);
    return ctx.ok('Mailed', `${what} is waiting in ${user.username}'s mailbox.`);
  },
};
