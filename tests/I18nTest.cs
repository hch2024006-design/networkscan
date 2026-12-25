#if I18N_TESTS
using System; using System.Linq; using System.Windows.Forms; using HachihiNetworkScanner.UI;
static class I18nTest { static int f=0; static void Ok(bool c,string n,string x=""){ Console.WriteLine((c?"PASS ":"FAIL ")+n+(c?"":"  "+x)); if(!c)f++; }
 static int Main(){
  I18n.SetForTest("vi");
  Ok(I18n.T("Báo cáo tổng quan")=="Báo cáo tổng quan","vi passthrough");
  Ok(I18n.TranslateDoc("<html lang=\"vi\">Báo cáo tổng quan")=="<html lang=\"vi\">Báo cáo tổng quan","doc passthrough in vi");
  I18n.SetForTest("en");
  Ok(I18n.T("Báo cáo tổng quan")=="Summary report","exact",I18n.T("Báo cáo tổng quan"));
  Ok(I18n.T("Hello")=="Hello","non-vi untouched");
  Ok(I18n.T("Đã xuất báo cáo HTML: C:\\a.html")=="HTML report exported: C:\\a.html","fragment concat",I18n.T("Đã xuất báo cáo HTML: C:\\a.html"));
  Ok(I18n.T("Đang kiểm tra bản mới...")=="Checking for a new version...","new key");
  string d=I18n.TranslateDoc("<html lang=\"vi\">\r\n<h1>Báo cáo tổng quan</h1>\r\n</html>");
  Ok(d.Contains("lang=\"en\"") && d.Contains("Summary report") && d.Contains("\r\n"),"doc",d);
  // pattern with {0}
  var tk=typeof(I18n).GetField("EnPairs",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static); var pairs=(string[])tk.GetValue(null);
  int total=0,bad=0,left=0; var ex=new System.Collections.Generic.List<string>();
  for(int i=0;i<pairs.Length;i+=2){ string k=pairs[i]; if(k.Contains("{")) { string filled=System.Text.RegularExpressions.Regex.Replace(k,@"\{\d+[^}]*\}","42"); string t=I18n.T(filled); total++; if(I18n.HasVi(t)){left++; if(ex.Count<8)ex.Add(filled+" => "+t);} continue;}
    total++; string r=I18n.T(k); if(r==k && pairs[i+1]!=k) bad++; if(I18n.HasVi(r)){ left++; if(ex.Count<8) ex.Add(k+" => "+r);} }
  Console.WriteLine("keys "+total+" untranslated-by-T "+bad+" still-vi "+left); foreach(var e in ex) Console.WriteLine("  "+e);
  Ok(bad==0,"every key translates");
  // formatted
  Ok(I18n.T(string.Format("Đã quét {0} thiết bị", 5)).Contains("5"),"fmt pattern keeps number", I18n.T(string.Format("Đã quét {0} thiết bị", 5)));
  // UI sweep
  var form=new Form(); var tab=new TabControl(); var tp=new TabPage("Tổng quan"); var lbl=new Label{Text="Cài đặt"}; var btn=new Button{Text="Hủy"};
  var dg=new DataGridView(); dg.Columns.Add("a","Thiết bị"); tp.Controls.AddRange(new Control[]{lbl,btn,dg}); tab.TabPages.Add(tp); form.Controls.Add(tab);
  var tb=new TextBox{Text="Cài đặt"}; form.Controls.Add(tb);
  form.Show(); I18n.Sweep();
  Ok(lbl.Text!="Cài đặt","label swept",lbl.Text); Ok(btn.Text=="Cancel","button",btn.Text); Ok(dg.Columns[0].HeaderText!="Thiết bị","grid header",dg.Columns[0].HeaderText);
  Ok(tb.Text=="Cài đặt","editable textbox untouched"); Ok(tp.Text!="Tổng quan","tab",tp.Text);
  // dich theo su kien: control moi them + doi chu -> dich ngay, khong can quet dinh ky
  I18n.SetForTest("en"); form.Controls.Add(new Label()); var typeI=typeof(I18n); typeI.GetMethod("Switch").Invoke(null,new object[]{"vi"}); typeI.GetMethod("Switch").Invoke(null,new object[]{"en"});
  lbl.Text="Cài đặt"; Ok(lbl.Text!="Cài đặt","TextChanged event translates at once",lbl.Text);
  var lbl2=new Label(); form.Controls.Add(lbl2); lbl2.Text="Hủy"; Ok(lbl2.Text=="Cancel","new control translated on change",lbl2.Text);
  var st=typeI.GetField("schedTimer",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).GetValue(null) as System.Windows.Forms.Timer;
  for(int i=0;i<30;i++){ Application.DoEvents(); System.Threading.Thread.Sleep(50);} 
  Ok(st==null || !st.Enabled,"one-shot timer stopped after running");
  // chuyen nguoc ve tieng Viet ngay (khong khoi dong lai)
  string tipEn=lbl.Text; I18n.SetForTest("en"); typeof(I18n).GetMethod("Sweep",new Type[0]).Invoke(null,null);
  var mi=typeof(I18n).GetMethod("Switch"); 
  mi.Invoke(null,new object[]{"vi"});
  Ok(lbl.Text=="Cài đặt","restore label to vi",lbl.Text); Ok(btn.Text=="Hủy","restore button",btn.Text); Ok(tp.Text=="Tổng quan","restore tab",tp.Text); Ok(dg.Columns[0].HeaderText=="Thiết bị","restore grid header",dg.Columns[0].HeaderText);
  mi.Invoke(null,new object[]{"en"});
  Ok(btn.Text=="Cancel" && lbl.Text==tipEn,"switch back to en",btn.Text+"/"+lbl.Text);
  mi.Invoke(null,new object[]{"vi"}); Ok(btn.Text=="Hủy","vi again");
  Console.WriteLine(lbl.Text+" | "+tp.Text+" | "+dg.Columns[0].HeaderText);
  Console.WriteLine(f==0?"ALL OK":"FAILED "+f); return f; } }
#endif
