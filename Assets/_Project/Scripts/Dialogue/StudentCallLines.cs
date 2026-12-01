namespace CrisisVR
{
    /// <summary>
    /// Llamadas de Miguel a los alumnos de la pizarra de Acto1.unity («Fila R, carpeta C. Adelante, por favor.»).
    /// Estas frases viven en C# (Act1ProjectReturn), no en Yarn, así que no tienen #line: propio. Se identifican con un ID
    /// derivado de la carpeta («llamada:f1c2») que se busca en la misma VoiceLibrary que las líneas de Yarn.
    /// El texto es el que ya se mostraba; el audio debe leerlo tal cual. Nombre de archivo: Miguel_llamada_f1c2.ogg
    /// (el nombre termina en la clave «llamada_f1c2», igual que las líneas de Yarn terminan en su ID).
    /// </summary>
    public static class StudentCallLines
    {
        public const string Speaker = "Miguel";
        public const string IdPrefix = "llamada:";

        /// <summary>Carpetas (fila, columna) que Miguel llama por lista, en el orden de Act1ProjectReturn. La tercera de la fila 1 es el participante (línea de Yarn).</summary>
        public static readonly (int row, int column)[] Known =
        {
            (1, 1), (1, 2),
            (1, 5), (2, 1), (2, 2), (2, 3), (2, 5), (3, 1), (3, 3), (3, 4), (3, 5), (4, 2), (4, 3), (4, 4),
        };

        public static string Key(int row, int column) => "llamada_f" + row + "c" + column;
        public static string Id(int row, int column) => IdPrefix + "f" + row + "c" + column;
        public static string FileName(int row, int column) => Speaker + "_" + Key(row, column) + ".ogg";
        public static string Text(int row, int column) => "Fila " + row + ", carpeta " + column + ". Adelante, por favor.";
    }
}
