# RutaLog · Operaciones logísticas

Proyecto Integrador III del Tecnológico Nacional de México. Entrega individual para **Estructura de Datos (AED-1026)**. Aplicación de escritorio en C# y Windows Forms sobre .NET 8.

## Abrir en Visual Studio

1. Extrae la carpeta completa. Abre `RutaLog.sln` en **Visual Studio 2022 17.8 o posterior**, en Windows, con la carga de trabajo **Desarrollo de escritorio de .NET** y el SDK .NET 8.
2. En el **Explorador de soluciones**, haz clic derecho en `RutaLog.WinForms` y elige **Establecer como proyecto de inicio**. Confirma que la barra superior muestra `RutaLog.WinForms` y pulsa **F5** o **Ctrl+F5**. Si aparece el aviso de biblioteca de clases, revisa el proyecto de inicio. Para compilar la solución sin ejecutarla, pulsa **Ctrl+Mayús+B**.
3. La primera apertura carga siete envíos ficticios. El catálogo, la auditoría y la pila se guardan en `%LOCALAPPDATA%\RutaLog\almacen.json`. Los cierres y pesos de la red son una simulación de la sesión.

La carpeta `ejecutable-win-x64` incluye la compilación publicada. Ejecuta `RutaLog.WinForms.exe` en Windows x64 con **.NET 8 Desktop Runtime x64**. Mantén juntos todos los archivos de esa carpeta.

## Demostración

| Pantalla | Operación verificable |
|---|---|
| Catálogo | Busca `RL-1002`. Revisa el valor FNV-1a, la cubeta y las comparaciones. Busca `ZZ-9999` para ver una búsqueda fallida en una cubeta ocupada. |
| Despacho | En un almacén recién creado, `RL-1002` precede a `RL-1003`, aunque `RL-1001` ingresó primero. Despacha la primera guía en `VH-01` y examina su carga. Luego marca la entrega. |
| Bitácora | Revierte la entrega y el despacho. Revisa que se restauren carga, estado y prioridad. La auditoría conserva las reversiones. |
| Red logística | Calcula Almacén central → Punto Río. Distancia inicial de 11 km. Cierra el tramo Almacén central–Hub Norte y observa 13 km. Prueba Punto Sierra para obtener «Sin ruta». |
| Rendimiento | Ejecuta el banco. Alterna CPU y comparaciones, y cambia entre ordenamiento y búsqueda. Exporta el CSV. |

**Atajos** · Ctrl+N abre el registro, Ctrl+F abre la búsqueda, Ctrl+Z revierte el último cambio.

## Código y evidencias

| Ruta | Contenido |
|---|---|
| `RutaLog.Core/Estructuras.cs` | Heap binario con referencias, pila enlazada, hash con encadenamiento y rehash. |
| `RutaLog.Core/Almacen.cs` | Modelos, reglas de negocio, reversión y persistencia JSON. |
| `RutaLog.Core/RedLogistica.cs` | Grafo ponderado, Dijkstra con decrease-key y reconstrucción recursiva. |
| `RutaLog.Core/Ordenacion.cs` | QuickSort introspectivo y MergeSort estable. |
| `RutaLog.Core/BancoPruebas.cs` | Banco empírico reproducible con CPU, tiempo real, comparaciones y CSV. |
| `RutaLog.WinForms/` | Presentación, gráficas, mapa y diálogos. |
| `RutaLog.Pruebas/` | Pruebas ejecutables de regresión y estrés. |
| `ejemplos/` | Salida real de pruebas, trazas y resultados del banco. |
| `documentacion/` | Reporte, presentación y guion de exposición individual. |

## Compilar y reproducir

Ejecuta en la carpeta de la solución con .NET 8.

```powershell
dotnet build RutaLog.sln -c Release
dotnet run --project RutaLog.Pruebas -c Release
dotnet run --project RutaLog.Pruebas -c Release -- --trazas
dotnet run --project RutaLog.Pruebas -c Release -- --benchmark ejemplos/rendimiento.csv
```

El núcleo y el ejecutable de pruebas funcionan también en Linux. La interfaz Windows Forms requiere Windows para su ejecución nativa. La compilación de la solución y las pruebas incluidas se verificaron con .NET 8. Completa los campos institucionales del reporte y la portada de las diapositivas con tus datos antes de la entrega.
