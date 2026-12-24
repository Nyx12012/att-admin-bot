const { SlashCommandBuilder } = require('discord.js');

module.exports = {
  data: new SlashCommandBuilder()
    .setName('plotrename')
    .setDescription('Give a plot a new name (plot owner if /plotrights allows it, or admin)')
    .addStringOption((o) => o.setName('plot').setDescription('Plot name').setRequired(true).setMaxLength(32).setAutocomplete(true))
    .addStringOption((o) => o.setName('name').setDescription('New name: letters, digits, _ or -').setRequired(true).setMaxLength(32)),
  access: 'everyone',

  async autocomplete(ctx, focused) {
    if (!ctx.server || focused.name !== 'plot') return [];
    const q = String(focused.value).toLowerCase();
    return Object.keys(ctx.bot.plots.doc(ctx.server)).filter((k) => k.includes(q)).slice(0, 25);
  },

  async run(ctx) {
    const s = ctx.needServer();
    const plots = ctx.bot.plots;
    const p = plots.get(s, ctx.opt('plot'));
    plots.needChange(ctx, p, 'name', 'rename');
    const old = p.name;
    plots.rename(s, p, ctx.opt('name'));
    ctx.note(`${old} to ${p.name}`);
    return ctx.ok('Plot renamed', `${old} is now called ${p.name}.`);
  },
};
