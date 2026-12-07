using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Conseiller IA : aide a la redaction, JAMAIS un diagnostic.
    // ------------------------------------------------------------------
    public class AiCounselorForm : TvForm
    {
        private Patient _patient;      // null = mode aide logicielle
        private ComboBox _task;
        private TextBox _input, _output;
        private FlatButton _send;
        private Label _disclaimer;
        private static JavaScriptSerializer _json = new JavaScriptSerializer();

        public const string SystemPrompt =
            "Tu es un assistant de redaction pour un cabinet dentaire francais. " +
            "Tu AIDES le praticien ou l'assistante a reformuler, expliquer et organiser ce qu'ils ont déjà decide et saisi. " +
            "Tu ne poses JAMAIS de diagnostic, tu ne detectes JAMAIS de caries ou de lesions sur des images (aucune image n'est envoyee de toute facon), " +
            "et tu ne recommandes pas un traitement comme s'il etait prescrit : tu reformules les elements fournis et tu proposes des formulations claires. " +
            "Reponds en francais, en langage simple, de facon concise et professionnelle.";

        public AiCounselorForm(Patient patient)
        {
            _patient = patient;
            Text = _patient != null ? "Conseiller IA - " + _patient.FullName() : "Aide ToothVibe (logiciel)";
            Size = new Size(760, 620);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ShowInTaskbar = false;

            // bandeau permanent
            _disclaimer = new Label();
            _disclaimer.Text = "Aide a la decision. Ne constitue pas un diagnostic et ne remplace pas le jugement du praticien.";
            _disclaimer.Dock = DockStyle.Top;
            _disclaimer.Height = 34;
            _disclaimer.BackColor = Color.FromArgb(255, 247, 230);
            _disclaimer.ForeColor = Color.FromArgb(146, 64, 14);
            _disclaimer.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _disclaimer.TextAlign = ContentAlignment.MiddleCenter;
            _disclaimer.Padding = new Padding(6);
            Controls.Add(_disclaimer);

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 92;
            top.BackColor = Theme.Bg;
            top.Padding = new Padding(16, 10, 16, 0);
            Controls.Add(top);
            top.BringToFront();

            Label t1 = Ui.Caption("Que souhaitez-vous ?", false, 9); t1.ForeColor = Theme.Muted; t1.Dock = DockStyle.Top;
            _task = Ui.Combo(); _task.Dock = DockStyle.Top;
            _task.Items.Add("Expliquer un plan de traitement ou un devis au patient");
            _task.Items.Add("Rediger un courrier au laboratoire de prothese");
            _task.Items.Add("Rediger un e-mail a un fournisseur");
            if (_patient != null) _task.Items.Add("Synthese du dossier pour le praticien");
            _task.Items.Add("Aide a l'organisation du cabinet / suggestions de reassort");
            _task.SelectedIndex = 0;

            Label t2 = Ui.Caption("Elements, contexte, brouillon (ce que vous avez déjà decide) :", false, 9);
            t2.ForeColor = Theme.Muted; t2.Dock = DockStyle.Top; t2.Padding = new Padding(0, 8, 0, 2);
            _input = new TextBox();
            _input.Multiline = true;
            _input.Dock = DockStyle.Fill;
            _input.BorderStyle = BorderStyle.FixedSingle;
            _input.Font = new Font("Segoe UI", 10f);
            // ordre inverse du visuel (dernier ajoute = en haut)
            top.Controls.Add(_input);
            top.Controls.Add(t2);
            top.Controls.Add(_task);
            top.Controls.Add(t1);

            Label t3 = Ui.Caption("Brouillon propose (modifiable, a relire avant tout usage) :", false, 9);
            t3.ForeColor = Theme.Muted; t3.Dock = DockStyle.Bottom; t3.Padding = new Padding(16, 4, 16, 2);
            Controls.Add(t3);
            _output = new TextBox();
            _output.Multiline = true;
            _output.Dock = DockStyle.Bottom;
            _output.Height = 220;
            _output.BorderStyle = BorderStyle.FixedSingle;
            _output.Font = new Font("Segoe UI", 10f);
            _output.ScrollBars = ScrollBars.Vertical;
            Controls.Add(_output);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton close = FlatButton.SecondaryBtn("Fermer");
            close.Click += delegate { Close(); };
            row.Controls.Add(close);
            FlatButton copy = FlatButton.SecondaryBtn("Copier le brouillon");
            copy.Click += delegate { if (_output.Text.Length > 0) { Clipboard.SetText(_output.Text); Ui.Notify("Brouillon copie."); } };
            row.Controls.Add(copy);
            _send = FlatButton.PrimaryBtn("Demander au conseiller");
            _send.Click += delegate { PrepareAndSend(); };
            row.Controls.Add(_send);

            // rappel des données envoyables
            Label dataNote = Ui.Muted("Les données du patient sont toujours pseudonymisees avant l'envoi. Aucune image (radio, scan) n'est jamais envoyee.");
            dataNote.Dock = DockStyle.Bottom;
            dataNote.Height = 26;
            dataNote.Padding = new Padding(16, 4, 16, 0);
            Controls.Add(dataNote);
        }

        private string BuildContext()
        {
            if (_patient == null) return _input.Text.Trim();
            // contexte dossier : resumes, puis pseudonymises
            string ctx = _input.Text.Trim();
            ctx += "\r\n\r\nElements du dossier (pseudonymises) :";
            List<Acte> actes = Store.ActesFor(_patient.Id);
            if (actes.Count > 0)
            {
                ctx += "\r\nActes recents :\r\n";
                foreach (Acte a in actes.Take(10))
                {
                    ctx += "- " + a.Date + " : " + a.Libelle + (a.ToothFdi > 0 ? " (dent " + a.ToothFdi + ")" : "") + "\r\n";
                }
            }
            List<Quote> quotes = Store.QuotesForPatient(_patient.Id);
            foreach (Quote q in quotes.Take(3))
            {
                ctx += "\r\nDevis " + q.Number + " (" + Labels.QuoteStatus(q.Status) + ", " + q.TotalTtc.ToString("0.00") + " EUR) :\r\n";
                foreach (QuoteLine l in Store.LinesFor(q.Id).Take(15))
                {
                    ctx += "- " + l.Libelle + (l.ToothFdi > 0 ? " (dent " + l.ToothFdi + ")" : "") + " x" + l.Qte + "\r\n";
                }
            }
            if (_patient.Allergies != "") ctx += "\r\nAllergies connues : " + _patient.Allergies + "\r\n";
            return ctx;
        }

        private void PrepareAndSend()
        {
            Settings s = Store.Data.Settings;
            if (!s.AiEnabled || string.IsNullOrEmpty(s.AiKey))
            {
                Ui.Error(this, "Le conseiller IA n'est pas encore configure.\n\nPour l'activer :\n1. Ouvrez Paramètres (role administrateur)\n2. Renseignez l'URL du fournisseur (ex : https://api.mistral.ai/v1), le modèle et la cle\n3. Activez le conseiller\n\nToothVibe reste pleinement utilisable sans le conseiller IA.");
                return;
            }
            if (string.IsNullOrEmpty(_input.Text.Trim()) && _patient == null)
            {
                Ui.Error(this, "Decrivez d'abord votre demande dans la zone de texte.");
                return;
            }

            string context = BuildContext();
            string redacted = Pseudonymizer.Pseudonymize(context, _patient);

            // consentement IA obligatoire si contexte patient
            if (_patient != null)
            {
                Consent c = Store.GetConsent(_patient.Id, "ia");
                if (c == null || !c.Granted)
                {
                    Ui.Error(this, "Le consentement IA de ce patient n'a pas ete accorde.\n\nOuvrez l'onglet Consentements de son dossier et cochez \"Aide a la redaction IA\".\nSans ce consentement, aucun envoi n'est possible.");
                    return;
                }
            }

            // fenêtre d'aperçu : ce qui part exactement
            Form preview = new TvForm();
            preview.Text = "Aperçu avant envoi - vérification obligatoire";
            preview.Size = new Size(700, 560);
            preview.StartPosition = FormStartPosition.CenterParent;
            preview.AutoScaleMode = AutoScaleMode.Dpi;
            preview.Font = new Font("Segoe UI", 9.5f);
            preview.BackColor = Theme.Bg;
            Label url = Ui.Caption("Destinataire : " + s.AiBaseUrl.TrimEnd('/') + "/chat/completions  (modèle : " + s.AiModel + ")", false, 9);
            url.ForeColor = Theme.Muted; url.Dock = DockStyle.Top; url.Padding = new Padding(12, 10, 12, 4);
            preview.Controls.Add(url);
            TextBox payload = new TextBox();
            payload.Multiline = true;
            payload.ReadOnly = true;
            payload.ScrollBars = ScrollBars.Vertical;
            payload.Dock = DockStyle.Fill;
            payload.Font = new Font("Consolas", 9f);
            payload.Text = redacted;
            preview.Controls.Add(payload);
            CheckBox agree = new CheckBox();
            agree.Dock = DockStyle.Top;
            agree.Text = "J'autorise l'envoi de ces données pseudonymisees a ce fournisseur. Ce n'est pas un diagnostic.";
            agree.Padding = new Padding(12, 6, 12, 4);
            preview.Controls.Add(agree);
            FlowLayoutRow prow = new FlowLayoutRow(preview);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { preview.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Envoyer");
            ok.Enabled = false;
            agree.CheckedChanged += delegate { ok.Enabled = agree.Checked; };
            ok.Click += delegate
            {
                preview.Close();
                DoSend(s, redacted);
            };
            prow.Controls.Add(cancel);
            prow.Controls.Add(ok);
            preview.ShowDialog(this);
        }

        private void DoSend(Settings s, string redacted)
        {
            _send.Enabled = false;
            _output.Text = "Envoi en cours...";
            string url = s.AiBaseUrl.TrimEnd('/') + "/chat/completions";
            string key = Store.GetAiKey();
            string model = s.AiModel;
            string sys = SystemPrompt;
            AiRequestLog log = new AiRequestLog();
            log.Id = Store.NewId();
            log.UserId = Store.CurrentUser != null ? Store.CurrentUser.Id : "";
            log.PatientId = _patient != null ? _patient.Id : "";
            log.PayloadRedacted = redacted;
            log.CreatedAt = Store.NowISO();

            ThreadPool.QueueUserWorkItem(delegate
            {
                string result = null;
                string error = null;
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "POST";
                    req.ContentType = "application/json";
                    req.Headers.Add("Authorization", "Bearer " + key);
                    req.Timeout = 60000;
                    Dictionary<string, object> body = new Dictionary<string, object>();
                    body["model"] = model;
                    body["temperature"] = 0.2;
                    List<Dictionary<string, string>> msgs = new List<Dictionary<string, string>>();
                    Dictionary<string, string> m1 = new Dictionary<string, string>();
                    m1["role"] = "system"; m1["content"] = sys;
                    msgs.Add(m1);
                    Dictionary<string, string> m2 = new Dictionary<string, string>();
                    m2["role"] = "user"; m2["content"] = redacted;
                    msgs.Add(m2);
                    body["messages"] = msgs;
                    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(_json.Serialize(body));
                    req.ContentLength = bytes.Length;
                    using (var rs = req.GetRequestStream()) rs.Write(bytes, 0, bytes.Length);
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (System.IO.StreamReader sr = new System.IO.StreamReader(resp.GetResponseStream()))
                    {
                        string json = sr.ReadToEnd();
                        Dictionary<string, object> parsed = _json.Deserialize<Dictionary<string, object>>(json);
                        if (parsed != null && parsed.ContainsKey("choices"))
                        {
                            object[] choices = parsed["choices"] as object[];
                            if (choices != null && choices.Length > 0)
                            {
                                Dictionary<string, object> choice = choices[0] as Dictionary<string, object>;
                                if (choice != null && choice.ContainsKey("message"))
                                {
                                    Dictionary<string, object> msg = choice["message"] as Dictionary<string, object>;
                                    if (msg != null && msg.ContainsKey("content")) result = msg["content"] as string;
                                }
                            }
                        }
                        if (result == null) error = "Reponse du fournisseur non exploitable.";
                    }
                }
                catch (Exception ex)
                {
                    error = "Échec de l'appel : " + ex.Message;
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        log.ResponseSummary = result != null ? result.Substring(0, Math.Min(300, result.Length)) : (error ?? "");
                        Store.Data.AiRequests.Add(log);
                        Store.Audit("ai.request", "ai_request", log.Id, "Envoi au conseiller IA" + (_patient != null ? " (dossier pseudonymise)" : " (aide logiciel)"), _patient != null ? _patient.Id : "");
                        Store.Save();
                        if (result != null)
                        {
                            _output.Text = result;
                            Ui.Notify("Brouillon recu : relisez et modifiez avant usage.");
                        }
                        else
                        {
                            _output.Text = "";
                            Ui.Error(this, error);
                        }
                        _send.Enabled = true;
                    });
                }
                catch { }
            });
        }
    }
}
