(This documentation page is referenced directly by the "Add Columns..." dialog box)

The Exchanges List at the left side of the user interface provides a list of captured (or loaded) [Web Exchanges](EXCHANGES.md). By default, the columns of this list show the most useful attributes of the Exchange, including the URL, request method, response size and content-type and so on. However, depending on your needs, you may find it useful to add new columns.

To do so, you can:

- Add a new column by right-clicking the column headers and choosing `Add Columns...` and then choosing what data to show in your new column. Currently, you can add columns for Request Headers, Response Headers, Flags on the Exchange, Timers, or miscellaneous computed columns. When you set the title for your new column, a leading # (e.g. `# Links`) will cause the column to sort numerically rather than as a string.

- Bind a script function to a new column; click Rules > Customize Rules and look for the `BindUIColumn` attribute to find a sample of doing this.
