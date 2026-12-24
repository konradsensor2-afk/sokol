namespace Sokol;

public static class Pages
{
	public static string Wrap(string title, string body)
	{
		return $"<!doctype html><html lang=pl><meta charset=utf-8><meta name=viewport content=\"width=device-width,initial-scale=1\"><title>{title}</title>\n<style>body{{margin:0;background:#151A10;color:#F2F4E4;font:17px/1.5 system-ui,sans-serif;padding:20px;max-width:520px;margin:auto}}h1{{border-bottom:6px solid;border-image:repeating-linear-gradient(120deg,#FFB01F 0 11px,#11150B 11px 22px) 6;padding-bottom:12px;text-transform:uppercase;letter-spacing:1px}}h1,h2{{color:#FFC04A;font-size:24px}}h2{{font-size:20px;margin:26px 0 0}}[hidden]{{display:none}}\n.b{{display:block;text-align:center;background:linear-gradient(#FFC24A,#DB8C18);border:2px solid #0E120A;outline:2px solid #FFB834;color:#12170A;padding:14px;text-decoration:none;font-weight:700}}\n.s{{font-size:13px;color:#BFC7A2;word-break:break-all}}.n{{word-break:normal;font-size:15px}}textarea{{width:100%;background:#0E120A;color:#fff;border:1px solid #6F7D48}}</style>\n<h1>SOKÓŁ CCTVG — {title}</h1>{body}";
	}
}
