using SmartBubble.Domain;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    const string CreateProject = "＋  New project|＋  Nouveau projet|＋  مشروع جديد";
    const string Continue = "Continue writing|Continuer la rédaction|متابعة الكتابة";
    const string Structure = "Thesis structure|Structure de la thèse|هيكل الرسالة";
    const string Complete = "Completed|Terminé|مكتمل";
    const string Started = "In progress|En cours|قيد العمل";
    const string Pending = "Not started|Non commencé|لم يبدأ";
    static readonly string[] InitialTitles = ["Cover page|Page de garde|صفحة العنوان", "Dedication|Dédicace|الإهداء", "Acknowledgements|Remerciements|الشكر", "Abstract|Résumé|الملخص", "Table of contents|Sommaire|المحتويات", "List of figures|Liste des figures|قائمة الأشكال", "List of tables|Liste des tableaux|قائمة الجداول", "List of abbreviations|Abréviations|الاختصارات", "General introduction|Introduction générale|المقدمة", "Chapter I|Chapitre I|الفصل الأول", "Chapter II|Chapitre II|الفصل الثاني", "General conclusion|Conclusion générale|الخاتمة", "Recommendations|Recommandations|التوصيات", "Bibliography|Bibliographie|المراجع", "Appendices|Annexes|الملاحق"];
    Outline NewOutline(Guid id) => Outline.Create(id, InitialTitles.Select(L));
    UIElement Projects()
    {
        var projects = vm.Projects;
        Guid? active = data.ActiveBook;
        var search = Input("", Search); search.Width = 180;
        var table = Stack();
        void Refresh()
        {
            table.Children.Clear();
            var filtered = projects.Where(p => StudioViewModel.Matches(search.Text, p.Title, p.Student, p.Degree, p.University, p.Year, p.Specialization)).OrderByDescending(p => p.Id == active).ToList();
            for (int i = 0; i < filtered.Count; i++)
            {
                var project = filtered[i];
                if (i == 0 && search.Text.Trim() != "") table.Children.Add(Pad(H(Search), 8));
                else if (i < 2 && search.Text.Trim() == "") table.Children.Add(Pad(T(i == 0 ? "Current project|Projet actuel|المشروع الحالي" : "Other projects|Autres projets|مشاريع أخرى", 14, "Muted", true), 8));
                var book = data.Book(project.Id); int progress = book?.Progress ?? 0;
                var more = More((OpenLabel, () => OpenBook(project)), (Edit, () => ProjectForm(project)),
                    (Rename, () => AskName(Rename, project.Title, title => UpdateProject(project with { Title = title }))),
                    (DeleteLabel, () =>
                    {
                        if (!Confirm("Delete thesis, sections, memory and chats?|Supprimer thèse, sections, mémoire et discussions ?|حذف الرسالة والأقسام والذاكرة والمحادثات؟")) return;
                        if (research.Project == project.Id) research.Bind(vm, null, null, "", []);

                        vm.Delete(project);
                    }
                ));
                var title = TLiteral(project.Title); title.FontSize = i == 0 ? 22 : 16; title.FontWeight = FontWeights.SemiBold;
                var info = Stack(Frame(T(project.Degree, 13, "Sky", true), right: more), title);
                if (project.Subtitle != "") info.Children.Add(TLiteral(project.Subtitle));
                info.Children.Add(Hint(string.Join("    ·    ", new[] { project.University, project.Year, book?.Modified.LocalDateTime.ToString("d") }.Where(x => !string.IsNullOrEmpty(x)))));
                info.Children.Add(Frame(Hint("Project progress|Progression|تقدم المشروع"), right: T(progress + "%", 14, "Positive", true)));
                var bar = new ProgressBar { Height = 6, Value = progress, Foreground = B("Positive"), Background = B("Line"), BorderThickness = new(0), Margin = new(4, 0, 4, 15) };
                info.Children.Add(bar);
                info.Children.Add(Row(Btn(i == 0 ? Continue : OpenLabel, () => OpenBook(project), i == 0)));
                UIElement? cover = null;
                if (i == 0 && ActualWidth > 950)
                {
                    var pageTitle = new TextBlock { Text = project.Title, FontFamily = new("Georgia"), FontSize = 12, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Black, MaxHeight = 100 };
                    cover = new Border
                    {
                        Width = 130,
                        Height = 183,
                        Background = Brushes.White,
                        CornerRadius = new(3),
                        Margin = new(4, 4, 30, 4),
                        Padding = new(12),
                        Child = Stack(new TextBlock { Text = project.University, TextWrapping = TextWrapping.Wrap, FontSize = 9, TextAlignment = TextAlignment.Center, Foreground = Brushes.DimGray, MaxHeight = 35 }, new Border { Height = 22 }, pageTitle)
                    };
                }
                table.Children.Add(Card(Frame(info, left: cover), i == 0 ? 24 : 14));
            }
            if (filtered.Count == 0) table.Children.Add(Card(Stack(Hint(Empty), Btn("Create first project|Créer un projet|إنشاء مشروع", () => ProjectForm())), 24));
        }
        search.TextChanged += (_, _) => Refresh(); Refresh();
        table.MaxWidth = 960;
        return Pad(Scroll(Stack(Header(Names[2], "Manage and continue your academic projects|Gérez vos projets universitaires|إدارة مشاريعك الأكاديمية", Btn(CreateProject, () => ProjectForm(), true)), Row(Hint(Search), search), Pad(table, 15))));
    }
    void UpdateProject(Thesis project)
    {
        var outline = data.Book(project.Id) ?? NewOutline(project.Id);
        data.SaveBook(outline with { Modified = DateTimeOffset.UtcNow }, project: project);
        if (vm.Active?.Id == project.Id) vm.Active = project;
    }
    void OpenBook(Thesis project)
    {
        var book = data.Book(project.Id);
        if (book == null) { book = NewOutline(project.Id); data.SaveBook(book); }
        data.ActiveBook = project.Id; vm.Active = project;
        session = new(data, book); structureOpen = false; draftMode = false; ribbonTab = 0;
        vm.Navigate(Screen.Workspace);
    }
    void ProjectForm(Thesis? old = null)
    {
        var p = old ?? new Thesis(Guid.NewGuid(), "", Degree: "Master", Language: vm.Options.Language);
        var title = Input(p.Title, TitleField); var sub = Input(p.Subtitle);
        var student = Input(p.Student); var year = Input(p.Year); var spec = Input(p.Specialization);
        var uni = Input(p.University); var faculty = Input(p.Faculty); var dept = Input(p.Department);
        var supervisor = Input(p.Supervisor); var language = Input(p.Language);
        string degree = p.Degree;
        string[] degrees = new[] { "Bachelor", "Master", "PhD", degree }.Distinct().ToArray();
        var pick = Pick(degrees, Array.IndexOf(degrees, degree), i => degree = degrees[i]);
        var logo = Input(p.Logo); var template = Input(p.Template);
        UIElement Browse(TextBox box, string filter) => Frame(box, right: Btn("…", () =>
        {
            var chooser = new OpenFileDialog { Filter = filter }; if (chooser.ShowDialog(this) == true) box.Text = chooser.FileName;
        }));
        var form = Stack(Field(L(TitleField) + " *", title), Field("Subtitle|Sous-titre|العنوان الفرعي", sub),
            Columns(2, Field("Student name|Étudiant|الطالب", student), Field("Degree|Diplôme|الدرجة", pick),
                Field("University|Université|الجامعة", uni), Field("Faculty|Faculté|الكلية", faculty),
                Field("Department|Département|القسم", dept), Field(Specialty, spec),
                Field("Supervisor|Directeur|المشرف", supervisor), Field("Academic year|Année universitaire|السنة الجامعية", year),
                Field(LanguageField, language), Field("University logo|Logo universitaire|شعار الجامعة", Browse(logo, "Images|*.jpg;*.png;*.jpeg"))),
            Field("Template|Modèle|القالب", Browse(template, "Templates|*.docx;*.dotx")));
        Form(old == null ? "Create a new thesis|Créer une thèse|إنشاء رسالة جديدة" : Edit, form, () =>
        {
            if (string.IsNullOrWhiteSpace(title.Text)) { title.Focus(); return false; }
            p = new(p.Id, title.Text.Trim(), sub.Text, student.Text, degree, spec.Text, uni.Text, faculty.Text, dept.Text, supervisor.Text, year.Text, language.Text, logo.Text, template.Text);
            UpdateProject(p); return true;
        }, old == null ? Create : Save, 670, () => { if (old == null) OpenBook(p); else Render(); });
    }
}
