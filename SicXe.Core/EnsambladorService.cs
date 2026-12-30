using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;

namespace ProyectoSoftwareSistemas
{
    public class RegistroObjetoSeccion
    {
        public string Seccion { get; set; } = "DEFAULT";
        public string Registro { get; set; } = "";
    }

    public class ResultadoEnsamblado
    {
        public List<LineaIntermedia> Lineas { get; set; } = new();
        public List<Seccion> Secciones { get; set; } = new();
        public List<string> ProgramaObjeto { get; set; } = new();
        public List<RegistroObjetoSeccion> RegistrosPorSeccion { get; set; } = new();
        public Dictionary<string, List<string>> ModulosObjeto { get; set; } = new();
        public List<string> ErroresAntlr { get; set; } = new();
        public List<string> ErroresLineas { get; set; } = new();
        public bool TieneErrores => ErroresAntlr.Count > 0 || ErroresLineas.Count > 0;
    }

    public class EnsambladorService
    {
        public ResultadoEnsamblado Ensamblar(string codigoFuente)
        {
            if (string.IsNullOrWhiteSpace(codigoFuente))
            {
                throw new ArgumentException("No hay código fuente para ensamblar.");
            }

            // Asegurar salto de línea final para la regla `line : label? statement NEWLINE`
            string textoNormalizado = codigoFuente.EndsWith("\n") ? codigoFuente : codigoFuente + "\n";

            var inputStream = new AntlrInputStream(textoNormalizado);
            var lexer = new SICXELexer(inputStream);

            var lexerErrorListener = new LexerErrorListener();
            lexer.RemoveErrorListeners();
            lexer.AddErrorListener(lexerErrorListener);

            var tokens = new CommonTokenStream(lexer);
            var parser = new SICXEParser(tokens);

            var parserErrorListener = new ParserErrorListener();
            parser.RemoveErrorListeners();
            parser.AddErrorListener(parserErrorListener);
            parser.BuildParseTree = true;

            IParseTree tree = parser.program();
            var root = tree as SICXEParser.ProgramContext;

            // Pasada 1
            var generadorIntermedio = new GeneradorArchivoIntermedio(root);
            List<LineaIntermedia> lineas = generadorIntermedio.GenerarLineas();
            List<Seccion> secciones = generadorIntermedio.GetSecciones();

            // Asegurar cálculo de longitudes y direcciones iniciales de bloques
            foreach (var sec in secciones)
            {
                int dir = 0;
                foreach (var b in sec.TABBLK.Values.OrderBy(x => x.Numero))
                {
                    b.Longitud = b.Locctr;
                    b.DirInicial = dir;
                    dir += b.Longitud;
                }
            }

            // Pasada 2
            var generadorCodigoObjeto = new GeneradorCodigoObjeto(secciones, lineas);
            generadorCodigoObjeto.Generar();

            // Pasada 3
            var generadorProgramaObjeto = new GeneradorProgramaObjeto(lineas, secciones);
            List<string> archivoObjeto = generadorProgramaObjeto.Generar();

            // Agrupar registros por sección
            var registrosPorSeccion = new List<RegistroObjetoSeccion>();
            var modulos = new Dictionary<string, List<string>>();
            string seccionActual = "DEFAULT";

            foreach (var reg in archivoObjeto)
            {
                if (reg.StartsWith("H") && reg.Length >= 7)
                {
                    seccionActual = reg.Substring(1, 6).Trim();
                    if (string.IsNullOrWhiteSpace(seccionActual))
                        seccionActual = "DEFAULT";
                }

                registrosPorSeccion.Add(new RegistroObjetoSeccion
                {
                    Seccion = seccionActual,
                    Registro = reg
                });

                if (!modulos.ContainsKey(seccionActual))
                    modulos[seccionActual] = new List<string>();

                modulos[seccionActual].Add(reg);
            }

            var erroresAntlr = lexerErrorListener.Errores.Concat(parserErrorListener.Errores).ToList();
            var erroresLineas = lineas
                .Where(l => !string.IsNullOrWhiteSpace(l.Errores))
                .Select(l => $"Línea {l.NumeroLinea} ({l.CodigoOp}): {l.Errores}")
                .ToList();

            return new ResultadoEnsamblado
            {
                Lineas = lineas,
                Secciones = secciones,
                ProgramaObjeto = archivoObjeto,
                RegistrosPorSeccion = registrosPorSeccion,
                ModulosObjeto = modulos,
                ErroresAntlr = erroresAntlr,
                ErroresLineas = erroresLineas
            };
        }
    }

    internal class ParserErrorListener : BaseErrorListener
    {
        public List<string> Errores { get; } = new();

        public override void SyntaxError(
            TextWriter output,
            IRecognizer recognizer,
            IToken offendingSymbol,
            int line,
            int charPositionInLine,
            string msg,
            RecognitionException e)
        {
            Errores.Add($"Error sintáctico en línea {line}, columna {charPositionInLine} (Token: {offendingSymbol?.Text}): {msg}");
        }
    }

    internal class LexerErrorListener : IAntlrErrorListener<int>
    {
        public List<string> Errores { get; } = new();

        public void SyntaxError(
            TextWriter output,
            IRecognizer recognizer,
            int offendingSymbol,
            int line,
            int charPositionInLine,
            string msg,
            RecognitionException e)
        {
            Errores.Add($"Error léxico en línea {line}, columna {charPositionInLine}: {msg}");
        }
    }
}
