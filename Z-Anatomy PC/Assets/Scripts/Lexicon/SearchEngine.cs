using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using System.Linq;
using System.Diagnostics;
using Debug = UnityEngine.Debug;

public class SearchEngine : MonoBehaviour
{
    private HashSet<GameObject> gameObjectFound = new HashSet<GameObject>();
    public TMP_InputField mainInputField;
    public GameObject emptyStateScreen;
    public GameObject deleteSearchBtn;
    public GameObject loadingAnim;

    private MeshManagement meshManagement;
    Lexicon treeViewCanvas;
    public static bool onSearch;
    public static SearchEngine Instance;

    private IEnumerator valueChangeCoroutine;
    private IEnumerator startsWithCoroutine;
    private IEnumerator containsCoroutine;

    private BodyPartVisibility[] allParts;

    private int search = 0;

    private void Awake()
    {
        Instance = this;
        allParts = GlobalVariables.Instance.globalParent.GetComponentsInChildren<BodyPartVisibility>();
    }

    void Start()
    {
        mainInputField.onValueChanged.AddListener(delegate { ValueChangeCheck(); });
        meshManagement = GetComponent<MeshManagement>();
        treeViewCanvas = GetComponent<Lexicon>();
    }

    public const int MaxRenderedResults = 200;
    public HashSet<string> ActiveSystemFilters = new HashSet<string>();
    public int LastResultCount { get; private set; }
    public bool LastWasCapped { get; private set; }
    public float LastSearchMs { get; private set; }
    public event System.Action<int, float, bool> OnSearchCompleted;

    private struct RankedMatch
    {
        public GameObject Obj;
        public string Synonym;
        public int Score;
    }

    public void ApplyExternalFilters()
    {
        ValueChangeCheck();
    }

    public void ValueChangeCheck()
    {
        gameObjectFound.Clear();
        StopAllCoroutines();

        string currentText = mainInputField != null ? mainInputField.text : "";
        bool hasFilters = ActiveSystemFilters != null && ActiveSystemFilters.Count > 0;
        if (deleteSearchBtn != null)
            deleteSearchBtn.SetActive(currentText.Length > 0);

        if (currentText.Length >= 2 || hasFilters)
        {
            treeViewCanvas.ReturnToOrigin();
            emptyStateScreen.SetActive(false);
            valueChangeCoroutine = RunScoredSearch(currentText);
            StartCoroutine(valueChangeCoroutine);

            if (!PanelsManagement.instance.lexOnScreen)
                PanelsManagement.instance.ShowLexicon();
        }
        else if (currentText.Length < 2 && onSearch)
        {
            treeViewCanvas.ResetAll();
            onSearch = false;
            LastResultCount = 0;
            LastWasCapped = false;
            LastSearchMs = 0f;
            emptyStateScreen.SetActive(false);
            loadingAnim.SetActive(false);
            OnSearchCompleted?.Invoke(0, 0f, false);
        }
    }

    private IEnumerator RunScoredSearch(string rawQuery)
    {
        Stopwatch watch = new Stopwatch();
        watch.Start();
        onSearch = true;
        loadingAnim.SetActive(true);

        Lexicon.Instance.ClearAllElements();

        string query = (rawQuery ?? "").Trim().ToLowerInvariant().RemoveAccents();
        bool hasQuery = query.Length >= 2;
        bool hasFilters = ActiveSystemFilters != null && ActiveSystemFilters.Count > 0;

        List<RankedMatch> matches = new List<RankedMatch>();
        int i = 0;

        foreach (var item in allParts)
        {
            if (item == null || item.CompareTag("Insertions") || item.CompareTag("Debug"))
                continue;

            if (hasFilters && !ActiveSystemFilters.Contains(item.tag))
                continue;

            if (!hasQuery)
            {
                if (gameObjectFound.Add(item.gameObject))
                {
                    matches.Add(new RankedMatch
                    {
                        Obj = item.gameObject,
                        Synonym = null,
                        Score = 10
                    });
                }
            }
            else
            {
                int score = ZAnatomy.UI.CommandPaletteUI.ScoreMatch(item.name, query);
                string matchedSynonym = null;

                if (score <= 0 && item.nameScript != null && item.nameScript.allSynonyms != null &&
                    Settings.languageIndex < item.nameScript.allSynonyms.Count && item.nameScript.HasSynonims())
                {
                    string[] synonyms = item.nameScript.allSynonyms[Settings.languageIndex];
                    if (synonyms != null)
                    {
                        for (int s = 0; s < synonyms.Length; s++)
                        {
                            int synScore = ZAnatomy.UI.CommandPaletteUI.ScoreMatch(synonyms[s], query);
                            if (synScore > 0)
                            {
                                score = synScore - 8;
                                matchedSynonym = synonyms[s];
                                break;
                            }
                        }
                    }
                }

                if (score > 0 && gameObjectFound.Add(item.gameObject))
                {
                    matches.Add(new RankedMatch
                    {
                        Obj = item.gameObject,
                        Synonym = matchedSynonym,
                        Score = score
                    });
                }
            }

            i++;
            if (i % 180 == 0)
                yield return null;
        }

        matches = matches
            .OrderByDescending(m => m.Score)
            .ThenBy(m => m.Obj.name)
            .ToList();

        int totalCount = matches.Count;
        bool capped = totalCount > MaxRenderedResults;
        int renderCount = capped ? MaxRenderedResults : totalCount;

        for (int r = 0; r < renderCount; r++)
        {
            treeViewCanvas.AddElement(matches[r].Obj, matches[r].Synonym);
            if ((r + 1) % 35 == 0)
                yield return null;
        }

        emptyStateScreen.SetActive(treeViewCanvas.elements.Count == 0);
        loadingAnim.SetActive(false);
        treeViewCanvas.ReturnToOrigin();

        watch.Stop();
        LastResultCount = totalCount;
        LastWasCapped = capped;
        LastSearchMs = (float)watch.Elapsed.TotalMilliseconds;
        OnSearchCompleted?.Invoke(LastResultCount, LastSearchMs, LastWasCapped);
        Debug.Log($"Search elapsed: {LastSearchMs:F1} ms ({totalCount} matches)");
    }

    IEnumerator StartWithChild(string input)
    {
        yield return null;
    }

    IEnumerator ContainsChild(string input)
    {
        yield return null;
    }

    IEnumerator RecursiveStartWithChild(Transform parent, string input)
    {
        search += parent.childCount;

        foreach (Transform child in parent)
        {
            string childN = child.name.ToLower().RemoveAccents();

            if (child.childCount > 0)
            {
                StartCoroutine(RecursiveStartWithChild(child, input));
            }
            if (childN.StartsWith(input.RemoveAccents()))
            {
                if(!gameObjectFound.Contains(child.gameObject))
                {
                    gameObjectFound.Add(child.gameObject);
                    treeViewCanvas.AddElement(child.gameObject);
                }
            }

            yield return null;
        }
        search -= parent.childCount;
    }

    IEnumerator RecursiveContainsChild(Transform parent, string input)
    {
        search += parent.childCount;

        foreach (Transform child in parent)
        {
            string childN = child.name.ToLower().RemoveAccents();

            if (child.childCount > 0)
            {
                StartCoroutine(RecursiveContainsChild(child, input));
            }
            if (childN.Contains(input.RemoveAccents()))
            {
                if (!gameObjectFound.Contains(child.gameObject))
                {
                    gameObjectFound.Add(child.gameObject);
                    treeViewCanvas.AddElement(child.gameObject);
                }
            }

            yield return null;

        }

        search -= parent.childCount;

    }

    public void AbortSearch()
    {
        if (!onSearch)
            return;

        StopAllCoroutines();
        treeViewCanvas.ResetAll();
        onSearch = false;
        emptyStateScreen.SetActive(false);
        loadingAnim.SetActive(false);
    }

    public void SetText(string text)
    {
        mainInputField.text = text;
    }

    public void ClearSearch()
    {
        mainInputField.text = "";
        emptyStateScreen.SetActive(false);
        loadingAnim.SetActive(false);
    }
}
