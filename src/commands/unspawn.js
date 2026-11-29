const { SlashCommandBuilder } = require('discord.js');
const { UserError } = require('../game/text');

module.exports = {
  data: new SlashCommandBuilder().setName('unspawn').setDescription('Undo your last spawn from the last 10 minutes (owner only by default)'),
  access: 'owner',

  async run(ctx) {
    const s = ctx.needOnline();
    const b = ctx.bot.spawns.last(s, ctx.user.id);
    if (!b) throw new UserError('Nothing to undo: no spawn of yours in the last 10 minutes.');
    const mins = Math.max(1, Math.round((Date.now() - b.at) / 60000));
    const n = b.entries.length;
    if (!(await ctx.confirm('Undo your last spawn?', `**${b.label}**, ${n} ${n === 1 ? 'thing' : 'things'}, about ${mins} min ago. Only what still exists unchanged is removed.`, { label: 'Undo' }))) return null;
    const r = await ctx.bot.spawns.undo(s, ctx.user.id);
    ctx.note(`${r.label}: removed ${r.removed} of ${r.total}`);
    return ctx.ok('Undone', `Removed ${r.removed} of ${r.total} from **${r.label}**.${r.skipped ? ` ${r.skipped} had changed (picked apart, destroyed or replaced) and were left alone.` : ''}`);
  },
};
